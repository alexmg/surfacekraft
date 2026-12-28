using System.Runtime.CompilerServices;
using AwesomeAssertions;
using Microsoft.Extensions.AI;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class IntelligentUiChatClientTests
{
    private sealed class ScriptedChatClient(
        params Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>[] turns)
        : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _turns = new(turns);

        public List<ChatOptions?> RecordedOptions { get; } = [];

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            RecordedOptions.Add(options);
            return _turns.Dequeue()(messages.ToList(), options, cancellationToken);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    [Fact]
    public async Task UseIntelligentUi_StreamsTransportNeutralDeltaAndPayloadContentWithoutAspNetCore()
    {
        var inner = new ScriptedChatClient((_, _, ct) => StreamDirectDeltas(ct));
        var client = inner.AsBuilder().UseIntelligentUi().Build();

        var deltas = new List<IntelligentUiDelta>();
        IntelligentUiPayloadContent? payload = null;

        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Make a box")]))
        {
            foreach (var content in update.Contents)
            {
                if (content is IntelligentUiDeltaContent d) deltas.Add(d.Delta);
                if (content is IntelligentUiPayloadContent p) payload = p;
            }
        }

        inner.RecordedOptions.Should().ContainSingle();
        inner.RecordedOptions[0]!.Tools.Should().Contain(t => t.Name == IntelligentUiConstants.ToolName);

        deltas.Should().NotBeEmpty();
        deltas[0].Kind.Should().Be(IntelligentUiDeltaKind.Snapshot);
        deltas[^1].Kind.Should().Be(IntelligentUiDeltaKind.Complete);
        payload.Should().NotBeNull();
        payload!.WasStreamed.Should().BeTrue();
        payload.Payload.Html.Should().Be("<div>Live MEAI</div>");

        static async IAsyncEnumerable<ChatResponseUpdate> StreamDirectDeltas([EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant,
                [new ToolArgsDeltaContent("call-m1", IntelligentUiConstants.ToolName, """{"initialHeight":300,"css":"div{padding:8px}","html":"<div>Live """, false)]);
            yield return new ChatResponseUpdate(ChatRole.Assistant,
                [new ToolArgsDeltaContent("call-m1", IntelligentUiConstants.ToolName, """MEAI</div>"}""", true)]);
        }
    }

    [Fact]
    public async Task UseIntelligentUi_BufferedValidationErrorTriggersRetryAndSucceeds()
    {
        var inner = new ScriptedChatClient(
            (_, _, ct) => StreamInvalid(ct),
            (_, _, ct) => StreamValid(ct));

        var client = inner.AsBuilder().UseIntelligentUi(opts =>
        {
            opts.MaxValidationRetries = 1;
        }).Build();

        IntelligentUiPayloadContent? finalPayload = null;
        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Make widget")]))
        {
            finalPayload ??= update.Contents.OfType<IntelligentUiPayloadContent>().FirstOrDefault();
        }

        inner.RecordedOptions.Should().HaveCount(2);
        finalPayload.Should().NotBeNull();
        finalPayload!.WasStreamed.Should().BeFalse();
        finalPayload.Payload.Html.Should().Be("<p>Clean</p>");

        static async IAsyncEnumerable<ChatResponseUpdate> StreamInvalid([EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, [
                new FunctionCallContent("bad-1", IntelligentUiConstants.ToolName, new Dictionary<string, object?>
                {
                    ["initialHeight"] = 300,
                    ["html"] = "<p>Bad</p>",
                    ["jsFunctions"] = "localStorage.setItem('k','v');",
                }),
            ]);
        }

        static async IAsyncEnumerable<ChatResponseUpdate> StreamValid([EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, [
                new FunctionCallContent("ok-2", IntelligentUiConstants.ToolName, new Dictionary<string, object?>
                {
                    ["initialHeight"] = 300,
                    ["html"] = "<p>Clean</p>",
                }),
            ]);
        }
    }
}
