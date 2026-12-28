using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using AwesomeAssertions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Surfacekraft.IntelligentUi.Hosting.AgUi;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class IntelligentUiArgsParserTests
{
    private static List<BaseEvent> Unwrap(IEnumerable<IntelligentUiDelta> deltas) =>
        deltas
            .Select(IntelligentUiSurfaceEmitter.FromDelta)
            .Select(u => u.RawRepresentation is ChatResponseUpdate cru ? cru.RawRepresentation : u.RawRepresentation)
            .OfType<BaseEvent>()
            .ToList();

    private static JsonArray ApplyPatches(IEnumerable<BaseEvent> events, out JsonObject state)
    {
        state = [];
        var appliedOps = new JsonArray();

        foreach (var ev in events)
        {
            if (ev is ActivitySnapshotEvent snap)
            {
                state = JsonNode.Parse(snap.Content.GetRawText())!.AsObject();
            }
            else if (ev is ActivityDeltaEvent delta)
            {
                var patchArr = JsonNode.Parse(delta.Patch.GetRawText())!.AsArray();
                foreach (var opNode in patchArr)
                {
                    var op = opNode!.AsObject();
                    appliedOps.Add(op.DeepClone());
                    var path = op["path"]!.GetValue<string>();
                    var value = op["value"]!.DeepClone();

                    if (path.EndsWith("/-", StringComparison.Ordinal))
                    {
                        var key = path[1..^2];
                        state[key]!.AsArray().Add(value);
                    }
                    else
                    {
                        var key = path[1..];
                        state[key] = value;
                    }
                }
            }
        }

        return appliedOps;
    }

    [Fact]
    public void Write_OrderedFullPayload_StreamsHtmlIncrementallyAndMatchesCopilotKitContract()
    {
        var parser = new IntelligentUiArgsParser("call-1");
        var allEvents = new List<BaseEvent>();

        // Chunk 1: initialHeight + placeholderMessages
        allEvents.AddRange(Unwrap(parser.Write("""{"initialHeight":420,"placeholderMessages":["Sketching","Styling"],"css":"body{color:red}","html":"<div class=\"card\">""")));
        // Chunk 2: more html
        allEvents.AddRange(Unwrap(parser.Write("""<h1>Hello</h1>""")));
        // Chunk 3: close html + jsFunctions + jsExpressions
        allEvents.AddRange(Unwrap(parser.Write("""</div>","jsFunctions":"function init(){return 1;}","jsExpressions":["init()","console.log(1)"]}""")));
        allEvents.AddRange(Unwrap(parser.Complete()));

        allEvents[0].Should().BeOfType<ActivitySnapshotEvent>();
        var snapshot = (ActivitySnapshotEvent)allEvents[0];
        snapshot.MessageId.Should().Be("call-1-activity");
        snapshot.ActivityType.Should().Be(IntelligentUiConstants.ActivityType);

        var appliedOps = ApplyPatches(allEvents, out var finalState);
        finalState["initialHeight"]!.GetValue<double>().Should().Be(420);
        finalState["generating"]!.GetValue<bool>().Should().BeFalse();
        finalState["css"]!.GetValue<string>().Should().Be("body{color:red}");
        finalState["cssComplete"]!.GetValue<bool>().Should().BeTrue();
        finalState["htmlComplete"]!.GetValue<bool>().Should().BeTrue();
        finalState["jsFunctions"]!.GetValue<string>().Should().Be("function init(){return 1;}");
        finalState["jsFunctionsComplete"]!.GetValue<bool>().Should().BeTrue();
        finalState["jsExpressionsComplete"]!.GetValue<bool>().Should().BeTrue();

        var htmlChunks = finalState["html"]!.AsArray().Select(n => n!.GetValue<string>()).ToList();
        htmlChunks.Count.Should().BeGreaterThanOrEqualTo(3);
        string.Concat(htmlChunks).Should().Be("""<div class="card"><h1>Hello</h1></div>""");

        finalState["placeholderMessages"]!.AsArray().Select(n => n!.GetValue<string>())
            .Should().Equal("Sketching", "Styling");
        finalState["jsExpressions"]!.AsArray().Select(n => n!.GetValue<string>())
            .Should().Equal("init()", "console.log(1)");

        // Verify cssComplete arrives before any /html/- chunk and htmlComplete arrives before jsFunctions.
        var paths = appliedOps.Select(n => n!["path"]!.GetValue<string>()).ToList();
        paths.IndexOf("/cssComplete").Should().BeLessThan(paths.IndexOf("/html/-"));
        paths.IndexOf("/htmlComplete").Should().BeLessThan(paths.IndexOf("/jsFunctions"));
        paths.Last().Should().Be("/generating");

        var payload = parser.BuildPayloadSnapshot();
        payload.InitialHeight.Should().Be(420);
        payload.Css.Should().Be("body{color:red}");
        payload.Html.Should().Be("""<div class="card"><h1>Hello</h1></div>""");
        payload.JsFunctions.Should().Be("function init(){return 1;}");
        payload.JsExpressions.Should().Equal("init()", "console.log(1)");
        parser.HasParseWarning.Should().BeFalse();
    }

    [Fact]
    public void Write_SingleCharacterChunksWithEscapesAndSurrogatePairs_NeverSplitsSurrogates()
    {
        // \uD83D\uDE80 is the rocket emoji (UTF-16 surrogate pair).
        const string json = """{"initialHeight":300,"css":"a{content:\"\n\t\"}","html":"<p>Hi \uD83D\uDE80 \"world\"\\ok</p>","jsExpressions":["go()"]}""";

        var parser = new IntelligentUiArgsParser("call-char");
        var allEvents = new List<BaseEvent>();

        foreach (var ch in json)
        {
            allEvents.AddRange(Unwrap(parser.Write(ch.ToString())));
        }

        allEvents.AddRange(Unwrap(parser.Complete()));

        ApplyPatches(allEvents, out var finalState);
        var htmlChunks = finalState["html"]!.AsArray().Select(n => n!.GetValue<string>()).ToList();
        htmlChunks.Should().NotBeEmpty();

        // Every emitted HTML chunk must be valid UTF-16 without dangling surrogates.
        foreach (var chunk in htmlChunks)
        {
            char.IsHighSurrogate(chunk[^1]).Should().BeFalse("high surrogates must wait for their low surrogate partner");
            char.IsLowSurrogate(chunk[0]).Should().BeFalse("low surrogates must stay paired with their high surrogate");
        }

        string.Concat(htmlChunks).Should().Be("<p>Hi \U0001F680 \"world\"\\ok</p>");
        finalState["css"]!.GetValue<string>().Should().Be("a{content:\"\n\t\"}");
        finalState["generating"]!.GetValue<bool>().Should().BeFalse();
        parser.HasParseWarning.Should().BeFalse();
    }

    [Fact]
    public void Write_ReorderedKeysAndNullOptionalFields_EmitsSnapshotBeforeFirstDeltaAndSkipsNulls()
    {
        const string json = """{"css":"p{margin:0}","initialHeight":512.5,"extra":{"nested":[1,2]},"jsFunctions":null,"html":"<p>ok</p>"}""";

        var parser = new IntelligentUiArgsParser("call-order");
        var events = Unwrap(parser.Write(json));
        events.AddRange(Unwrap(parser.Complete()));

        // First event MUST be ACTIVITY_SNAPSHOT even though css arrived before initialHeight.
        events[0].Should().BeOfType<ActivitySnapshotEvent>();
        var snapshot = (ActivitySnapshotEvent)events[0];
        snapshot.Content.TryGetProperty("initialHeight", out _).Should().BeFalse();

        ApplyPatches(events, out var finalState);
        finalState["initialHeight"]!.GetValue<double>().Should().Be(512.5);
        finalState["css"]!.GetValue<string>().Should().Be("p{margin:0}");
        finalState["htmlComplete"]!.GetValue<bool>().Should().BeTrue();
        finalState.ContainsKey("jsFunctions").Should().BeFalse("null optional fields must not emit invalid add patches");
        finalState["generating"]!.GetValue<bool>().Should().BeFalse();
        parser.HasParseWarning.Should().BeFalse();
    }

    [Fact]
    public void Complete_CalledTwice_IsIdempotent()
    {
        var parser = new IntelligentUiArgsParser("call-idem");
        var e1 = Unwrap(parser.Write("""{"initialHeight":200,"html":"<div/>"}"""));
        var c1 = Unwrap(parser.Complete());
        var c2 = Unwrap(parser.Complete());

        e1.Should().NotBeEmpty();
        c1.Should().ContainSingle();
        c2.Should().BeEmpty();
    }
}
