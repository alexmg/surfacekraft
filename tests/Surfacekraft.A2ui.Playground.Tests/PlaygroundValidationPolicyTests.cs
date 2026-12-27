using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Catalogs;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class PlaygroundValidationPolicyTests
{
    private const string PlaygroundCatalogId = CatalogService.PlaygroundCatalogId;

    [Theory]
    [InlineData(null, false, 1, true, "repair")]
    [InlineData("""{}""", false, 1, true, "repair")]
    [InlineData("""{"strict":false}""", false, 1, true, "repair")]
    [InlineData("""{"validationMode":"repair"}""", false, 1, true, "repair")]
    [InlineData("""{"validationMode":"fallback"}""", false, 1, true, "repair")]
    [InlineData("""{"strict":true}""", true, 0, false, "strict")]
    [InlineData("""{"validationMode":"strict"}""", true, 0, false, "strict")]
    [InlineData("""{"validationMode":"STRICT"}""", true, 0, false, "strict")]
    [InlineData("""{"strict":true,"maxCompileRetries":3,"enableExpressToDirectJsonFallback":true}""", true, 0, false, "strict")]
    [InlineData("""{"maxCompileRetries":0,"enableExpressToDirectJsonFallback":false}""", true, 0, false, "strict")]
    [InlineData("""{"maxCompileRetries":2,"enableExpressToDirectJsonFallback":false}""", false, 2, false, "repair")]
    [InlineData("""{"strict":"invalid","validationMode":123,"maxCompileRetries":-2,"enableExpressToDirectJsonFallback":"yes"}""", false, 1, true, "repair")]
    public void Resolve_MapsForwardedPropertiesToValidationPolicy(
        string? forwardedPropsJson,
        bool expectedStrict,
        int expectedMaxRetries,
        bool expectedEnableFallback,
        string expectedMode)
    {
        JsonElement? forwardedProps = forwardedPropsJson is null
            ? null
            : JsonDocument.Parse(forwardedPropsJson).RootElement.Clone();

        var policy = PlaygroundValidationPolicy.Resolve(forwardedProps);

        policy.Strict.Should().Be(expectedStrict);
        policy.MaxCompileRetries.Should().Be(expectedMaxRetries);
        policy.EnableExpressToDirectJsonFallback.Should().Be(expectedEnableFallback);
        policy.ValidationMode.Should().Be(expectedMode);
    }

    [Fact]
    public void ApplyTo_SetsRetryAndFallbackOnChatOptions_WithoutOverwritingExistingA2uiOptions()
    {
        var chatOptions = new ChatOptions().WithA2ui(req =>
        {
            req.SurfaceId = "custom-surface";
            req.Format = A2uiInferenceFormat.Express;
        });

        PlaygroundValidationPolicy.StrictPolicy.ApplyTo(chatOptions);

        chatOptions.TryGetA2uiOptions(out var a2uiOptions).Should().BeTrue();
        a2uiOptions.Should().NotBeNull();
        a2uiOptions!.SurfaceId.Should().Be("custom-surface");
        a2uiOptions.Format.Should().Be(A2uiInferenceFormat.Express);
        a2uiOptions.MaxCompileRetries.Should().Be(0);
        a2uiOptions.EnableExpressToDirectJsonFallback.Should().BeFalse();

        var repairPolicy = PlaygroundValidationPolicy.Resolve(
            JsonDocument.Parse("""{"validationMode":"repair"}""").RootElement.Clone());
        repairPolicy.ApplyTo(chatOptions);

        a2uiOptions.MaxCompileRetries.Should().Be(1);
        a2uiOptions.EnableExpressToDirectJsonFallback.Should().BeTrue();
    }

    [Theory]
    [InlineData("""{"format":"express","strict":true}""")]
    [InlineData("""{"format":"express","validationMode":"strict"}""")]
    public async Task AguiRunEndpoint_StrictMode_ExpressCompileError_FailsWithoutRetryOrFallback(string forwardedPropsJson)
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = UnknownStrictWidget()\n</a2ui>");

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-strict-express",
            ["runId"] = "run-strict-express",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build strict UI" },
            },
            ["forwardedProps"] = JsonNode.Parse(forwardedPropsJson)!.AsObject(),
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        fakeLlm.RecordedCalls.Should().HaveCount(1);

        events.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").Should().BeFalse();

        var pipelineEvents = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["name"]?.GetValue<string>() == "a2ui.pipeline")
            .Select(e => e["value"]!.AsObject())
            .ToList();

        var runStart = pipelineEvents.Single(v => v["stage"]?.GetValue<string>() == "run:start");
        runStart["validationMode"]?.GetValue<string>().Should().Be("strict");
        runStart["strict"]?.GetValue<bool>().Should().BeTrue();
        runStart["maxCompileRetries"]?.GetValue<int>().Should().Be(0);
        runStart["enableFallback"]?.GetValue<bool>().Should().BeFalse();

        var attempts = pipelineEvents.Where(v => v["stage"]?.GetValue<string>() == "attempt:start").ToList();
        attempts.Should().ContainSingle();
        attempts[0]["attempt"]?.GetValue<int>().Should().Be(1);
        attempts[0]["isFallback"]?.GetValue<bool>().Should().BeFalse();

        pipelineEvents.Where(v => v["stage"]?.GetValue<string>() == "validate").Should().BeEmpty();

        var errorEvent = pipelineEvents.Single(v => v["stage"]?.GetValue<string>() == "error");
        errorEvent["failed"]?.GetValue<bool>().Should().BeTrue();
        errorEvent["attempts"]?.GetValue<int>().Should().Be(1);
        errorEvent["retries"]?.GetValue<int>().Should().Be(0);
        errorEvent["usedFallback"]?.GetValue<bool>().Should().BeFalse();
        errorEvent["detail"]?.GetValue<string>().Should().Contain("UnknownStrictWidget");
    }

    [Theory]
    [InlineData("""{"format":"express"}""")]
    [InlineData("""{"format":"express","validationMode":"repair","strict":false}""")]
    public async Task AguiRunEndpoint_RepairMode_ExpressCompileError_RetriesAndFallsBackToDirectJson(string forwardedPropsJson)
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = BrokenExpressOne()\n</a2ui>");
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = BrokenExpressTwo()\n</a2ui>");
        fakeLlm.EnqueueTextReply($$"""
            <a2ui-json>
            [
              {
                "version": "1.0",
                "createSurface": {
                  "surfaceId": "fallback-surface",
                  "catalogId": "{{PlaygroundCatalogId}}"
                }
              },
              {
                "version": "1.0",
                "updateComponents": {
                  "surfaceId": "fallback-surface",
                  "components": [
                    { "id": "root", "component": "Column", "children": ["hdr"] },
                    { "id": "hdr", "component": "Heading", "text": "Recovered JSON" }
                  ]
                }
              }
            ]
            </a2ui-json>
            """);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-repair-express",
            ["runId"] = "run-repair-express",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build resilient UI" },
            },
            ["forwardedProps"] = JsonNode.Parse(forwardedPropsJson)!.AsObject(),
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        fakeLlm.RecordedCalls.Should().HaveCount(3);

        events.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").Should().BeTrue();

        var pipelineEvents = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["name"]?.GetValue<string>() == "a2ui.pipeline")
            .Select(e => e["value"]!.AsObject())
            .ToList();

        var runStart = pipelineEvents.Single(v => v["stage"]?.GetValue<string>() == "run:start");
        runStart["validationMode"]?.GetValue<string>().Should().Be("repair");
        runStart["strict"]?.GetValue<bool>().Should().BeFalse();
        runStart["maxCompileRetries"]?.GetValue<int>().Should().Be(1);
        runStart["enableFallback"]?.GetValue<bool>().Should().BeTrue();

        var stats = pipelineEvents.Single(v => v["stage"]?.GetValue<string>() == "format:stats");
        stats["format"]?.GetValue<string>().Should().Be("json");
        stats["attempts"]?.GetValue<int>().Should().Be(3);
        stats["retries"]?.GetValue<int>().Should().Be(1);
        stats["usedFallback"]?.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task AguiRunEndpoint_StrictMode_DirectJsonError_FailsWithoutRetry()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("<a2ui-json>{not valid json</a2ui-json>");

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-strict-json",
            ["runId"] = "run-strict-json",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build strict JSON UI" },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["format"] = "json",
                ["validationMode"] = "strict",
                ["strict"] = true,
            },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        fakeLlm.RecordedCalls.Should().HaveCount(1);

        var pipelineEvents = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["name"]?.GetValue<string>() == "a2ui.pipeline")
            .Select(e => e["value"]!.AsObject())
            .ToList();

        var attempts = pipelineEvents.Where(v => v["stage"]?.GetValue<string>() == "attempt:start").ToList();
        attempts.Should().ContainSingle();
        attempts[0]["format"]?.GetValue<string>().Should().Be("json");
        attempts[0]["isFallback"]?.GetValue<bool>().Should().BeFalse();

        pipelineEvents.Where(v => v["stage"]?.GetValue<string>() == "validate").Should().BeEmpty();

        var errorEvent = pipelineEvents.Single(v => v["stage"]?.GetValue<string>() == "error");
        errorEvent["failed"]?.GetValue<bool>().Should().BeTrue();
        errorEvent["attempts"]?.GetValue<int>().Should().Be(1);
        errorEvent["retries"]?.GetValue<int>().Should().Be(0);
        errorEvent["usedFallback"]?.GetValue<bool>().Should().BeFalse();
    }

    private sealed class FakeStreamingChatClient : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _handlers = new();

        public List<IReadOnlyList<ChatMessage>> RecordedCalls { get; } = [];

        public void EnqueueTextReply(string reply, int chunkSize = 24)
        {
            _handlers.Enqueue((_, ct) => StreamChunks(reply, chunkSize, ct));
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Sample agent uses streaming.");

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            RecordedCalls.Add(list);
            if (_handlers.Count == 0)
            {
                throw new InvalidOperationException("No fake LLM reply queued.");
            }

            return _handlers.Dequeue()(list, cancellationToken);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }

        private static async IAsyncEnumerable<ChatResponseUpdate> StreamChunks(
            string reply,
            int chunkSize,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            for (var i = 0; i < reply.Length; i += chunkSize)
            {
                ct.ThrowIfCancellationRequested();
                var slice = reply.Substring(i, Math.Min(chunkSize, reply.Length - i));
                yield return new ChatResponseUpdate(ChatRole.Assistant, slice);
                await Task.Yield();
            }
        }
    }

    private sealed class PlaygroundFactory(FakeStreamingChatClient chatClient)
        : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("OPENAI_ENDPOINT", "https://example.invalid/v1");
            builder.UseSetting("OPENAI_MODEL", "gpt-test-model");
            builder.UseSetting("OPENAI_API_KEY", "test-key");
            builder.UseSetting("PLAYGROUND_FRONTEND_URL", "http://127.0.0.1:3199");
            builder.UseSetting("CODE_ANALYZER_ENABLED", "false");
            builder.UseSetting("MCP_APPS_DEMO_ENABLED", "false");
            builder.UseSetting("PLAYGROUND_MCP_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-pg-test-{Guid.NewGuid():N}", "mcp.json"));
            builder.UseSetting("PLAYGROUND_PROVIDERS_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-pg-test-{Guid.NewGuid():N}", "providers.json"));

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IChatClient>();
                services.AddSingleton<IChatClient>(chatClient);
            });
        }
    }

    private static async Task<List<JsonObject>> ParseSseEventsAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/event-stream");

        var raw = await response.Content.ReadAsStringAsync();
        var events = new List<JsonObject>();
        foreach (var line in raw.Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("data:", StringComparison.Ordinal))
            {
                continue;
            }

            var json = trimmed["data:".Length..].Trim();
            if (json.Length == 0 || json == "[DONE]")
            {
                continue;
            }

            if (JsonNode.Parse(json) is JsonObject obj)
            {
                events.Add(obj);
            }
        }

        return events;
    }
}
