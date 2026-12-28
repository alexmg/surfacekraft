using System.Runtime.CompilerServices;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.AI;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class MultiProviderDeltaExtractorTests
{
    private sealed record FakeAnthropicStart(int Index, string Id, string Name);
    private sealed record FakeAnthropicDelta(int Index, string PartialJson);
    private sealed record FakeAnthropicStop(int Index);

    private sealed record FakeGeminiCall(string Id, string Name, string ArgsJson);

    private sealed record FakeBedrockStart(int ContentBlockIndex, string ToolUseId, string Name);
    private sealed record FakeBedrockDelta(int ContentBlockIndex, string Input);
    private sealed record FakeBedrockStop(int ContentBlockIndex);

    private sealed class FixtureStreamChatClient(IReadOnlyList<ChatResponseUpdate> updates) : IChatClient
    {
        public ChatClientMetadata Metadata { get; } = new("provider-fixture");

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var u in updates)
            {
                await Task.Yield();
                yield return u;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    [Fact]
    public async Task AnthropicAdapterPlugin_StreamsDeltasThroughIntelligentUiChatClient()
    {
        var ct = TestContext.Current.CancellationToken;
        var factory = ToolArgsDeltaExtractorBuilder
            .CreateState<Dictionary<int, (string Id, string Name)>>()
            .On<FakeAnthropicStart>((state, s) =>
            {
                state[s.Index] = (s.Id, s.Name);
                return new ToolArgsDeltaContent(s.Id, s.Name, string.Empty);
            })
            .On<FakeAnthropicDelta>((state, d) =>
                state.TryGetValue(d.Index, out var call)
                    ? new ToolArgsDeltaContent(call.Id, call.Name, d.PartialJson)
                    : null)
            .On<FakeAnthropicStop>((state, stop) =>
                state.TryGetValue(stop.Index, out var call)
                    ? new ToolArgsDeltaContent(call.Id, call.Name, string.Empty, isCompleted: true)
                    : null)
            .BuildFactory();

        var updates = new List<ChatResponseUpdate>
        {
            new(ChatRole.Assistant, []) { RawRepresentation = new FakeAnthropicStart(0, "toolu_01", IntelligentUiConstants.ToolName) },
            new(ChatRole.Assistant, []) { RawRepresentation = new FakeAnthropicDelta(0, """{"initialHeight":340,"css":"p{color:green}","html":"<p>Anthropic""") },
            new(ChatRole.Assistant, []) { RawRepresentation = new FakeAnthropicDelta(0, """ Streamed</p>"}""") },
            new(ChatRole.Assistant, []) { RawRepresentation = new FakeAnthropicStop(0) },
        };

        var options = new IntelligentUiChatClientOptions();
        options.ExtractorFactories.Add(factory);

        using var client = new IntelligentUiChatClient(new FixtureStreamChatClient(updates), options);
        var (deltas, payload) = await CollectAsync(client, ct);

        deltas.Should().Contain(d => d.Kind == IntelligentUiDeltaKind.Snapshot);
        deltas.Should().Contain(d => d.Kind == IntelligentUiDeltaKind.Complete);
        payload.Should().NotBeNull();
        payload!.WasStreamed.Should().BeTrue();
        payload.ToolCallId.Should().Be("toolu_01");
        payload.Payload.Html.Should().Be("<p>Anthropic Streamed</p>");
    }

    [Fact]
    public async Task GeminiAdapterPlugin_StreamsDeltasThroughIntelligentUiChatClient()
    {
        var ct = TestContext.Current.CancellationToken;
        var factory = new DelegateToolArgsDeltaExtractorFactory(() =>
            ToolArgsDeltaExtractorBuilder.For<FakeGeminiCall>(g =>
                new ToolArgsDeltaContent(g.Id, g.Name, g.ArgsJson, isCompleted: true)));

        var updates = new List<ChatResponseUpdate>
        {
            new(ChatRole.Assistant, [])
            {
                RawRepresentation = new FakeGeminiCall(
                    "gem-1",
                    IntelligentUiConstants.ToolName,
                    """{"initialHeight":300,"css":".g{}","html":"<div class='g'>Gemini</div>"}"""),
            },
        };

        var options = new IntelligentUiChatClientOptions();
        options.ExtractorFactories.Add(factory);

        using var client = new IntelligentUiChatClient(new FixtureStreamChatClient(updates), options);
        var (_, payload) = await CollectAsync(client, ct);

        payload.Should().NotBeNull();
        payload!.WasStreamed.Should().BeTrue();
        payload.ToolCallId.Should().Be("gem-1");
        payload.Payload.Html.Should().Be("<div class='g'>Gemini</div>");
    }

    [Fact]
    public async Task BedrockAdapterPlugin_StreamsDeltasThroughIntelligentUiChatClient()
    {
        var ct = TestContext.Current.CancellationToken;
        var factory = ToolArgsDeltaExtractorBuilder
            .CreateState<Dictionary<int, (string Id, string Name)>>()
            .On<FakeBedrockStart>((state, s) =>
            {
                state[s.ContentBlockIndex] = (s.ToolUseId, s.Name);
                return new ToolArgsDeltaContent(s.ToolUseId, s.Name, string.Empty);
            })
            .On<FakeBedrockDelta>((state, d) =>
                state.TryGetValue(d.ContentBlockIndex, out var call)
                    ? new ToolArgsDeltaContent(call.Id, call.Name, d.Input)
                    : null)
            .On<FakeBedrockStop>((state, stop) =>
                state.TryGetValue(stop.ContentBlockIndex, out var call)
                    ? new ToolArgsDeltaContent(call.Id, call.Name, string.Empty, isCompleted: true)
                    : null)
            .BuildFactory();

        var updates = new List<ChatResponseUpdate>
        {
            new(ChatRole.Assistant, []) { RawRepresentation = new FakeBedrockStart(1, "bedrock_tu_1", IntelligentUiConstants.ToolName) },
            new(ChatRole.Assistant, []) { RawRepresentation = new FakeBedrockDelta(1, """{"initialHeight":280,"css":"h1{}","html":"<h1>Bedrock""") },
            new(ChatRole.Assistant, []) { RawRepresentation = new FakeBedrockDelta(1, """ OK</h1>"}""") },
            new(ChatRole.Assistant, []) { RawRepresentation = new FakeBedrockStop(1) },
        };

        var options = new IntelligentUiChatClientOptions();
        options.ExtractorFactories.Add(factory);

        using var client = new IntelligentUiChatClient(new FixtureStreamChatClient(updates), options);
        var (_, payload) = await CollectAsync(client, ct);

        payload.Should().NotBeNull();
        payload!.WasStreamed.Should().BeTrue();
        payload.ToolCallId.Should().Be("bedrock_tu_1");
        payload.Payload.Html.Should().Be("<h1>Bedrock OK</h1>");
    }

    [Fact]
    public async Task BuiltInJsonElementExtractor_HandlesOpenAiResponsesApiRawJson_AndBufferedFallbackWorks()
    {
        var ct = TestContext.Current.CancellationToken;
        using var doc1 = JsonDocument.Parse($$$"""{"type":"response.output_item.added","output_index":0,"item":{"id":"fc_1","type":"function_call","call_id":"resp_1","name":"{{{IntelligentUiConstants.ToolName}}}"}}""");
        using var doc2 = JsonDocument.Parse("""{"type":"response.function_call_arguments.delta","output_index":0,"item_id":"fc_1","delta":"{\"initialHeight\":250,\"css\":\"div{}\",\"html\":\"<div>Responses API</div>\"}"}""");
        using var doc3 = JsonDocument.Parse("""{"type":"response.function_call_arguments.done","output_index":0,"item_id":"fc_1"}""");

        var streamedUpdates = new List<ChatResponseUpdate>
        {
            new(ChatRole.Assistant, []) { RawRepresentation = doc1.RootElement.Clone() },
            new(ChatRole.Assistant, []) { RawRepresentation = doc2.RootElement.Clone() },
            new(ChatRole.Assistant, []) { RawRepresentation = doc3.RootElement.Clone() },
        };

        using var streamedClient = new IntelligentUiChatClient(new FixtureStreamChatClient(streamedUpdates));
        var (_, streamedPayload) = await CollectAsync(streamedClient, ct);
        streamedPayload.Should().NotBeNull();
        streamedPayload!.WasStreamed.Should().BeTrue();
        streamedPayload.Payload.Html.Should().Be("<div>Responses API</div>");

        // Buffered fallback when provider only emits a finalized FunctionCallContent
        var bufferedArgs = new Dictionary<string, object?>
        {
            ["initialHeight"] = 240.0,
            ["css"] = "span{}",
            ["html"] = "<span>Buffered Fallback</span>",
        };
        var bufferedUpdates = new List<ChatResponseUpdate>
        {
            new(ChatRole.Assistant, [new FunctionCallContent("buf-1", IntelligentUiConstants.ToolName, bufferedArgs)]),
        };

        using var bufferedClient = new IntelligentUiChatClient(new FixtureStreamChatClient(bufferedUpdates));
        var (_, bufferedPayload) = await CollectAsync(bufferedClient, ct);
        bufferedPayload.Should().NotBeNull();
        bufferedPayload!.WasStreamed.Should().BeFalse();
        bufferedPayload.Payload.Html.Should().Be("<span>Buffered Fallback</span>");
    }

    private static async Task<(List<IntelligentUiDelta> Deltas, IntelligentUiPayloadContent? Payload)> CollectAsync(
        IChatClient client,
        CancellationToken ct)
    {
        var deltas = new List<IntelligentUiDelta>();
        IntelligentUiPayloadContent? payload = null;
        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Go")], cancellationToken: ct))
        {
            foreach (var c in update.Contents)
            {
                if (c is IntelligentUiDeltaContent d) deltas.Add(d.Delta);
                if (c is IntelligentUiPayloadContent p) payload = p;
            }
        }

        return (deltas, payload);
    }
}
