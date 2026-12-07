using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework.Tests;

public sealed class EventConvertersTests
{
    [Fact]
    public void EventToPartConverter_ConvertEvent_ConvertsToolResultEvent()
    {
        var converter = new EventToPartConverter<TestEvent>(
            toolResultEventExtractor: TryGetToolResult,
            version: A2uiVersion.V09);
        var toolResult = new Dictionary<string, object>
        {
            [SendA2uiToClientToolset.ValidatedA2uiJsonKey] = new JsonArray
            {
                new JsonObject { ["id"] = "tool-part" },
            },
        };
        var @event = new TestEvent(ToolName: SendA2uiToClientToolset.ToolName, ToolResult: toolResult);

        var parts = converter.ConvertEvent(@event);

        var part = Assert.Single(parts);
        Assert.True(A2uiA2a.IsA2uiPart(part));
        var data = Assert.IsType<JsonObject>(part.Data);
        Assert.Equal("tool-part", data["id"]!.GetValue<string>());
    }

    [Fact]
    public void EventToPartConverter_ConvertEvent_ConvertsTaggedTextEvent()
    {
        var converter = new EventToPartConverter<TestEvent>(
            textEventExtractor: TryGetText,
            version: A2uiVersion.V09);
        var @event = new TestEvent(Text: "prefix<a2ui-json>[{\"id\":\"text-part\"}]</a2ui-json>suffix");

        var parts = converter.ConvertEvent(@event);

        var part = Assert.Single(parts);
        Assert.True(A2uiA2a.IsA2uiPart(part));
        var data = Assert.IsType<JsonObject>(part.Data);
        Assert.Equal("text-part", data["id"]!.GetValue<string>());
    }

    [Fact]
    public void EventToPartConverter_ConvertEvent_UsesStreamingParserAcrossChunkEvents()
    {
        var converter = new EventToPartConverter<TestEvent>(
            textEventExtractor: TryGetText,
            version: A2uiVersion.V09,
            textMode: EventTextMode.StreamingChunk);
        var firstChunk = new TestEvent(Text: "before<a2ui-json>[{\"id\":\"chunk-part\"}]");
        var secondChunk = new TestEvent(Text: "</a2ui-json>after");

        var firstParts = converter.ConvertEvent(firstChunk);
        var secondParts = converter.ConvertEvent(secondChunk);
        var allParts = firstParts.Concat(secondParts).ToList();

        var part = Assert.Single(allParts);
        Assert.True(A2uiA2a.IsA2uiPart(part));
        var data = Assert.IsType<JsonObject>(part.Data);
        Assert.Equal("chunk-part", data["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task EventToPartConverter_ConvertAsync_InterceptsEventStream()
    {
        var converter = new EventToPartConverter<TestEvent>(
            textEventExtractor: TryGetText,
            toolResultEventExtractor: TryGetToolResult,
            version: A2uiVersion.V09);
        var events = GetEvents();
        var results = new List<EventConversionResult<TestEvent>>();

        await foreach (var result in converter.ConvertAsync(events))
        {
            results.Add(result);
        }

        Assert.Equal(3, results.Count);
        Assert.Empty(results[0].Parts);
        Assert.Single(results[1].Parts);
        Assert.Single(results[2].Parts);
    }

    [Fact]
    public void EventToPartConverter_ConvertEvent_IgnoresNonA2uiToolCalls()
    {
        var converter = new EventToPartConverter<TestEvent>(
            toolResultEventExtractor: TryGetToolResult,
            version: A2uiVersion.V09);
        var toolResult = new Dictionary<string, object>
        {
            [SendA2uiToClientToolset.ValidatedA2uiJsonKey] = new JsonArray
            {
                new JsonObject { ["id"] = "ignored" },
            },
        };
        var @event = new TestEvent(ToolName: "other_tool", ToolResult: toolResult);

        var parts = converter.ConvertEvent(@event);

        Assert.Empty(parts);
    }

    [Fact]
    public void EventToPartConverter_Constructor_ThrowsWhenNoExtractorsProvided()
    {
        Assert.Throws<InvalidOperationException>(() => new EventToPartConverter<TestEvent>());
    }

    private static bool TryGetText(TestEvent @event, out string text)
    {
        text = @event.Text ?? string.Empty;
        return @event.Text is not null;
    }

    private static bool TryGetToolResult(
        TestEvent @event,
        out string toolName,
        out IReadOnlyDictionary<string, object> toolResult)
    {
        toolName = @event.ToolName ?? string.Empty;
        toolResult = @event.ToolResult ?? new Dictionary<string, object>();
        return @event.ToolName is not null && @event.ToolResult is not null;
    }

    private static async IAsyncEnumerable<TestEvent> GetEvents()
    {
        yield return new TestEvent(Text: "plain text");
        yield return new TestEvent(Text: "<a2ui-json>[{\"id\":\"stream-1\"}]</a2ui-json>");
        yield return new TestEvent(
            ToolName: SendA2uiToClientToolset.ToolName,
            ToolResult: new Dictionary<string, object>
            {
                [SendA2uiToClientToolset.ValidatedA2uiJsonKey] = new JsonArray
                {
                    new JsonObject { ["id"] = "stream-2" },
                },
            });
        await Task.CompletedTask;
    }

    private sealed record TestEvent(
        string? Text = null,
        string? ToolName = null,
        IReadOnlyDictionary<string, object>? ToolResult = null);
}
