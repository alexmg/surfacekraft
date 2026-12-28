using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Surfacekraft.Abstractions;
using Surfacekraft.McpApps.Hosting.AgUi;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpAppsChatClientTests
{
    private sealed class PartialStreamingToolChatClient(McpAppToolWrapper wrapper) : IChatClient
    {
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
            // Simulate raw JSON SSE tool-call argument deltas (Anthropic shape) via JsonElementToolArgsDeltaExtractor
            using var startDoc = JsonDocument.Parse(
                """{"type":"content_block_start","index":0,"content_block":{"type":"tool_use","id":"call-p1","name":"get_forecast"}}""");
            yield return new ChatResponseUpdate { RawRepresentation = startDoc.RootElement.Clone() };

            await Task.Yield();
            using var delta1Doc = JsonDocument.Parse(
                """{"type":"content_block_delta","index":0,"delta":{"type":"input_json_delta","partial_json":"{\"city\":\"Mel"}}""");
            yield return new ChatResponseUpdate { RawRepresentation = delta1Doc.RootElement.Clone() };

            await Task.Yield();
            using var delta2Doc = JsonDocument.Parse(
                """{"type":"content_block_delta","index":0,"delta":{"type":"input_json_delta","partial_json":"bourne\"}"}}""");
            yield return new ChatResponseUpdate { RawRepresentation = delta2Doc.RootElement.Clone() };

            using var stopDoc = JsonDocument.Parse("""{"type":"content_block_stop","index":0}""");
            yield return new ChatResponseUpdate { RawRepresentation = stopDoc.RootElement.Clone() };

            // Now invoke the wrapped MCP App tool (simulating FunctionInvokingChatClient execution)
            var result = await wrapper.InvokeAsync(
                new AIFunctionArguments(new Dictionary<string, object?> { ["city"] = "Melbourne" }),
                cancellationToken);

            yield return new ChatResponseUpdate(ChatRole.Assistant, $"Summary: {result}");
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    [Fact]
    public async Task UseMcpApps_EmitsPartialToolInputPrefetchesResourceOnceAndEmitsLaunchAndResultWithoutAspNetCore()
    {
        var loaderCalls = 0;
        var snapshot = new McpAppResourceSnapshot(
            "ui://weather/card.html",
            "<!doctype html><html><body>Weather</body></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));

        var rawTool = AIFunctionFactory.Create((string city) => $"22C in {city}", "get_forecast");
        var registry = new InMemoryMcpAppHostRegistry();
        var options = new McpAppHostOptions();
        var wrapper = new McpAppToolWrapper(
            rawTool,
            serverId: "weather",
            serverName: "Weather",
            rawToolName: "get_forecast",
            toolMetadata: new McpAppToolMetadata("ui://weather/card.html", []),
            resourceLoader: (_, _) =>
            {
                Interlocked.Increment(ref loaderCalls);
                return Task.FromResult<McpAppResourceSnapshot?>(snapshot);
            },
            registry: registry,
            options: options);

        var inner = new PartialStreamingToolChatClient(wrapper);
        var client = inner.AsBuilder().UseMcpApps().Build();

        var seenContents = new List<AIContent>();
        await foreach (var update in client.GetStreamingResponseAsync(
            [new ChatMessage(ChatRole.User, "Weather in Melbourne?")],
            new ChatOptions { Tools = [wrapper] }))
        {
            seenContents.AddRange(update.Contents);
        }

        var partials = seenContents.OfType<McpAppToolInputPartialContent>().ToList();
        var launch = seenContents.OfType<McpAppLaunchContent>().Single();
        var result = seenContents.OfType<McpAppResultContent>().Single();

        partials.Should().NotBeEmpty();
        partials.Any(p => p.PartialArguments?["city"]?.GetValue<string>() == "Melbourne").Should().BeTrue();
        partials.Select(p => p.AppId).Distinct().Should().ContainSingle().Which.Should().Be(launch.Record.AppId);
        result.AppId.Should().Be(launch.Record.AppId);
        result.IsError.Should().BeFalse();
        result.ToolResult.ToJsonString().Should().Contain("22C in Melbourne");

        // Early prefetch reused by McpAppToolWrapper -> loaded exactly once.
        loaderCalls.Should().Be(1);

        // Verify ordering: partial -> launch -> result
        var firstPartialIdx = seenContents.FindIndex(c => c is McpAppToolInputPartialContent);
        var launchIdx = seenContents.FindIndex(c => c is McpAppLaunchContent);
        var resultIdx = seenContents.FindIndex(c => c is McpAppResultContent);
        firstPartialIdx.Should().BeLessThan(launchIdx);
        launchIdx.Should().BeLessThan(resultIdx);
    }

    [Fact]
    public async Task UseMcpApps_InsideOuterEventContextScope_ForwardsPartialLaunchAndResultWithoutShadowing()
    {
        var loaderCalls = 0;
        var snapshot = new McpAppResourceSnapshot(
            "ui://weather/card.html",
            "<!doctype html><html><body>Weather</body></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));

        var rawTool = AIFunctionFactory.Create((string city) => $"22C in {city}", "get_forecast");
        var registry = new InMemoryMcpAppHostRegistry();
        var options = new McpAppHostOptions();
        var wrapper = new McpAppToolWrapper(
            rawTool,
            serverId: "weather",
            serverName: "Weather",
            rawToolName: "get_forecast",
            toolMetadata: new McpAppToolMetadata("ui://weather/card.html", []),
            resourceLoader: (_, _) =>
            {
                Interlocked.Increment(ref loaderCalls);
                return Task.FromResult<McpAppResourceSnapshot?>(snapshot);
            },
            registry: registry,
            options: options);

        var inner = new PartialStreamingToolChatClient(wrapper);
        var client = inner.AsBuilder().UseMcpApps().Build();

        var outerEvents = new List<AIContent>();
        var streamContents = new List<AIContent>();

        using (McpAppEventContext.BeginScope(content =>
        {
            lock (outerEvents)
            {
                outerEvents.Add(content);
            }
        }))
        {
            await foreach (var update in client.GetStreamingResponseAsync(
                [new ChatMessage(ChatRole.User, "Weather in Melbourne?")],
                new ChatOptions { Tools = [wrapper] }))
            {
                streamContents.AddRange(update.Contents);
            }
        }

        // All MCP App lifecycle events flow through the outer sink (e.g. McpAppAguiBridgeAgent) without shadowing.
        streamContents.Where(c => c is McpAppToolInputPartialContent or McpAppLaunchContent or McpAppResultContent)
            .Should().BeEmpty();

        var partials = outerEvents.OfType<McpAppToolInputPartialContent>().ToList();
        var launch = outerEvents.OfType<McpAppLaunchContent>().Single();
        var result = outerEvents.OfType<McpAppResultContent>().Single();

        partials.Should().NotBeEmpty();
        partials.Any(p => p.PartialArguments?["city"]?.GetValue<string>() == "Melbourne").Should().BeTrue();
        partials.Select(p => p.AppId).Distinct().Should().ContainSingle().Which.Should().Be(launch.Record.AppId);
        result.AppId.Should().Be(launch.Record.AppId);
        loaderCalls.Should().Be(1);

        var firstPartialIdx = outerEvents.FindIndex(c => c is McpAppToolInputPartialContent);
        var launchIdx = outerEvents.FindIndex(c => c is McpAppLaunchContent);
        var resultIdx = outerEvents.FindIndex(c => c is McpAppResultContent);
        firstPartialIdx.Should().BeLessThan(launchIdx);
        launchIdx.Should().BeLessThan(resultIdx);
    }

    private sealed class NonStreamingOnlyChatClient(McpAppToolWrapper wrapper) : IChatClient
    {
        public int GetResponseCalls { get; private set; }

        public async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            GetResponseCalls++;
            var result = await wrapper.InvokeAsync(
                new AIFunctionArguments(new Dictionary<string, object?> { ["city"] = "Sydney" }),
                cancellationToken);
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, $"Summary: {result}"));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("GetResponseAsync must not force streaming on the inner client.");

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    [Fact]
    public async Task UseMcpApps_GetResponseAsync_UsesInnerNonStreamingCallAndCollectsEmittedContents()
    {
        var snapshot = new McpAppResourceSnapshot(
            "ui://weather/card.html",
            "<!doctype html><html><body>Weather</body></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));

        var rawTool = AIFunctionFactory.Create((string city) => $"24C in {city}", "get_forecast");
        var wrapper = new McpAppToolWrapper(
            rawTool,
            serverId: "weather",
            serverName: "Weather",
            rawToolName: "get_forecast",
            toolMetadata: new McpAppToolMetadata("ui://weather/card.html", []),
            resourceLoader: (_, _) => Task.FromResult<McpAppResourceSnapshot?>(snapshot),
            registry: new InMemoryMcpAppHostRegistry(),
            options: new McpAppHostOptions());

        var inner = new NonStreamingOnlyChatClient(wrapper);
        var client = inner.AsBuilder().UseMcpApps().Build();

        var response = await client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "Weather in Sydney?")],
            new ChatOptions { Tools = [wrapper] });

        inner.GetResponseCalls.Should().Be(1);
        response.Messages.SelectMany(m => m.Contents).OfType<McpAppLaunchContent>().Should().ContainSingle();
        response.Messages.SelectMany(m => m.Contents).OfType<McpAppResultContent>().Should().ContainSingle();
        response.Text.Should().Contain("24C in Sydney");
    }
}
