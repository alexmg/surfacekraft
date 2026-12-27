using System.Diagnostics;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Catalogs;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class PlaygroundBackendTests
{
    private const string PlaygroundCatalogId = CatalogService.PlaygroundCatalogId;

    private sealed class FakeStreamingChatClient : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _handlers = new();

        public List<IReadOnlyList<ChatMessage>> RecordedCalls { get; } = [];

        public void EnqueueTextReply(string reply, int chunkSize = 24)
        {
            _handlers.Enqueue((_, ct) => StreamChunks(reply, chunkSize, ct));
        }

        public void EnqueueHandler(Func<IReadOnlyList<ChatMessage>, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> handler)
        {
            _handlers.Enqueue(handler);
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

    private sealed class PlaygroundFactory(
        FakeStreamingChatClient chatClient,
        bool configureModel = true,
        string? aspireDashboardUrl = null)
        : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("OPENAI_ENDPOINT", configureModel ? "https://example.invalid/v1" : "");
            builder.UseSetting("OPENAI_MODEL", configureModel ? "gpt-test-model" : "");
            builder.UseSetting("OPENAI_API_KEY", configureModel ? "test-key" : "");
            builder.UseSetting("PLAYGROUND_FRONTEND_URL", "http://127.0.0.1:3199");
            builder.UseSetting("CODE_ANALYZER_ENABLED", "false");
            builder.UseSetting("MCP_APPS_DEMO_ENABLED", "false");
            builder.UseSetting("PLAYGROUND_MCP_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-pg-test-{Guid.NewGuid():N}", "mcp.json"));
            builder.UseSetting("PLAYGROUND_PROVIDERS_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-pg-test-{Guid.NewGuid():N}", "providers.json"));
            if (aspireDashboardUrl is not null)
            {
                builder.UseSetting("ASPIRE_DASHBOARD_URL", aspireDashboardUrl);
            }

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

    [Fact]
    public async Task CompanionEndpoints_InfoModelsConnectAndStop_ReturnExpectedShapes()
    {
        var fakeLlm = new FakeStreamingChatClient();
        using var factory = new PlaygroundFactory(fakeLlm, configureModel: true);
        using var client = factory.CreateClient();

        // GET /api/agui/info
        var infoResp = await client.GetAsync("/api/agui/info");
        infoResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var infoJson = JsonNode.Parse(await infoResp.Content.ReadAsStringAsync())!.AsObject();
        infoJson["agents"]?["default"]?["name"]?.GetValue<string>().Should().Be("default");
        infoJson["audioFileTranscriptionEnabled"]?.GetValue<bool>().Should().BeFalse();

        // GET /api/models
        var modelsResp = await client.GetAsync("/api/models");
        modelsResp.StatusCode.Should().Be(HttpStatusCode.OK);
        modelsResp.Headers.CacheControl?.NoStore.Should().BeTrue();
        var modelsJson = JsonNode.Parse(await modelsResp.Content.ReadAsStringAsync())!.AsObject();
        modelsJson["defaultModel"]!.GetValue<string>().Should().Be("gpt-test-model");
        var models = modelsJson["models"]!.AsArray().OfType<JsonObject>().ToList();
        var model = models.Should().ContainSingle().Subject;
        model["id"]!.GetValue<string>().Should().Be("gpt-test-model");
        model["label"]!.GetValue<string>().Should().Be("gpt-test-model");
        model["available"]!.GetValue<bool>().Should().BeTrue();
        model["note"]!.GetValue<string>().Should().Be("example.invalid");

        // POST /api/agui/agent/default/connect
        var connectResp = await client.PostAsync(
            "/api/agui/agent/default/connect",
            new StringContent("""{"threadId":"t-1"}""", Encoding.UTF8, "application/json"));
        connectResp.StatusCode.Should().Be(HttpStatusCode.OK);
        connectResp.Content.Headers.ContentType?.MediaType.Should().Be("text/event-stream");

        // POST /api/agui/agent/default/stop/{threadId} (idle thread)
        var stopResp = await client.PostAsync(
            "/api/agui/agent/default/stop/t-idle",
            new StringContent("{}", Encoding.UTF8, "application/json"));
        stopResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var stopJson = JsonNode.Parse(await stopResp.Content.ReadAsStringAsync())!.AsObject();
        stopJson["stopped"]!.GetValue<bool>().Should().BeFalse();

        // Unknown body key rejected with 400
        var badStopResp = await client.PostAsync(
            "/api/agui/agent/default/stop/t-idle",
            new StringContent("""{"unknown":true}""", Encoding.UTF8, "application/json"));
        badStopResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ModelsEndpoint_WhenUnconfigured_ReturnsUnavailableEntry()
    {
        var fakeLlm = new FakeStreamingChatClient();
        using var factory = new PlaygroundFactory(fakeLlm, configureModel: false);
        using var client = factory.CreateClient();

        var modelsResp = await client.GetAsync("/api/models");
        modelsResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var modelsJson = JsonNode.Parse(await modelsResp.Content.ReadAsStringAsync())!.AsObject();
        modelsJson["defaultModel"]!.GetValue<string>().Should().Be("unconfigured");
        var model = modelsJson["models"]!.AsArray().OfType<JsonObject>().Should().ContainSingle().Subject;
        model["id"]!.GetValue<string>().Should().Be("unconfigured");
        model["available"]!.GetValue<bool>().Should().BeFalse();
        model["reason"]!.GetValue<string>().Should().Contain("OPENAI_");
    }

    [Fact]
    public async Task ExpressEndpoint_DecompilesAndRenamesNonIdentifierIds()
    {
        var fakeLlm = new FakeStreamingChatClient();
        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var payload = new JsonObject
        {
            ["ops"] = new JsonArray
            {
                new JsonObject
                {
                    ["version"] = "1.0",
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "flight-1",
                        ["catalogId"] = PlaygroundCatalogId,
                        ["components"] = new JsonArray
                        {
                            new JsonObject { ["id"] = "hdr-1", ["component"] = "Heading", ["text"] = "Flights" },
                            new JsonObject { ["id"] = "f-nonstop", ["component"] = "Badge", ["label"] = "Nonstop" },
                            new JsonObject
                            {
                                ["id"] = "root",
                                ["component"] = "Column",
                                ["children"] = new JsonArray("hdr-1", "f-nonstop"),
                            },
                        },
                    },
                },
            },
        };

        var resp = await client.PostAsync(
            "/api/express",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = JsonNode.Parse(await resp.Content.ReadAsStringAsync())!.AsObject();
        body["renamed"]!.GetValue<int>().Should().Be(2);
        var express = body["express"]!.GetValue<string>();
        express.Should().Contain("hdr_1 = Heading(");
        express.Should().Contain("f_nonstop = Badge(");
        express.Should().Contain("root = Column([hdr_1, f_nonstop])");

        // Invalid payload -> 400
        var badResp = await client.PostAsync(
            "/api/express",
            new StringContent("""{"ops":[]}""", Encoding.UTF8, "application/json"));
        badResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AguiRunEndpoint_ExpressMode_StreamsPipelineAndSurfaceEvents()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = Column([hdr, kpi], gap="md")
            hdr = Heading("Revenue Dashboard", subtitle="Q4 EMEA results")
            kpi = Stat("ARR", "$4.2M", delta="+12%", trend="up")
            </a2ui>
            """, chunkSize: 19);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-express-1",
            ["runId"] = "run-express-1",
            ["messages"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "msg-1",
                    ["role"] = "user",
                    ["content"] = "Show Q4 revenue KPIs",
                },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["mode"] = "auto",
                ["model"] = "gpt",
                ["format"] = "express",
            },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var types = events.Select(e => e["type"]?.GetValue<string>()).ToList();

        types.Should().Contain("RUN_STARTED");
        types.Should().Contain("RUN_FINISHED");
        types.Should().Contain("ACTIVITY_SNAPSHOT");
        types.Should().Contain("ACTIVITY_DELTA");
        types.Should().Contain("CUSTOM");

        var snapshot = events.First(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT");
        snapshot["activityType"]?.GetValue<string>().Should().Be("a2ui-surface");
        snapshot["messageId"]?.GetValue<string>().Should().StartWith("a2ui:ui-");
        snapshot["content"]?["catalogId"]?.GetValue<string>().Should().Be(PlaygroundCatalogId);

        var pipelineStages = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["name"]?.GetValue<string>() == "a2ui.pipeline")
            .Select(e => e["value"]?["stage"]?.GetValue<string>())
            .ToList();

        pipelineStages.Should().Contain(["run:start", "route:decided", "compose:start", "compose:first-token", "compose:component", "paint", "validate", "format:stats", "done"]);

        var runStartEvent = events.First(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "run:start");
        runStartEvent["value"]?["model"]?.GetValue<string>().Should().Be("gpt-test-model");

        var statsEvent = events.Last(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "format:stats");
        statsEvent["value"]?["format"]?.GetValue<string>().Should().Be("express");
        statsEvent["value"]?["jsonChars"]?.GetValue<int>().Should().BeGreaterThan(0);
        statsEvent["value"]?["expressChars"]?.GetValue<int>().Should().BeGreaterThan(0);

        // Final delta should close the surface with status "ready"
        var lastDelta = events.Last(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA");
        lastDelta["patch"]!.AsArray().OfType<JsonObject>()
            .Any(p =>
                p["path"]?.GetValue<string>() == "/status" &&
                p["value"]?.GetValue<string>() == "ready")
            .Should().BeTrue();
    }

    [Fact]
    public async Task AguiRunEndpoint_DirectJsonMode_StreamsSurfaceEvents()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply($$"""
            <a2ui-json>
            [
              {
                "version": "1.0",
                "createSurface": {
                  "surfaceId": "ignored-by-host-norm",
                  "catalogId": "{{PlaygroundCatalogId}}"
                }
              },
              {
                "version": "1.0",
                "updateComponents": {
                  "surfaceId": "ignored-by-host-norm",
                  "components": [
                    { "id": "root", "component": "Column", "children": ["hdr"] },
                    { "id": "hdr", "component": "Heading", "text": "JSON Mode Works" }
                  ]
                }
              }
            ]
            </a2ui-json>
            """, chunkSize: 31);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-json-1",
            ["runId"] = "run-json-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build in JSON mode" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "json" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        events.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").Should().BeTrue();
        var statsEvent = events.Last(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "format:stats");
        statsEvent["value"]?["format"]?.GetValue<string>().Should().Be("json");
    }

    [Fact]
    public async Task AguiRunEndpoint_ExpressCompileError_RetriesOnceAndSucceeds()
    {
        var fakeLlm = new FakeStreamingChatClient();
        // Attempt 1: invalid component name
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = NotARealWidget("oops")
            </a2ui>
            """);
        // Attempt 2: corrected valid Express
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = Column([hdr])
            hdr = Heading("Recovered Successfully")
            </a2ui>
            """);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-retry-1",
            ["runId"] = "run-retry-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Make a heading" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        fakeLlm.RecordedCalls.Should().HaveCount(2);
        fakeLlm.RecordedCalls[1].Last().Text.Should().Contain("NotARealWidget");

        events.Any(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "validate" &&
            e["value"]?["retry"]?.GetValue<bool>() == true &&
            e["value"]?["rawError"]?.GetValue<string>()?.Contains("NotARealWidget") == true).Should().BeTrue();

        events.Count(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "attempt:start").Should().Be(2);

        events.Any(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "validate" &&
            e["value"]?["ok"]?.GetValue<bool>() == true).Should().BeTrue();

        var statsEvent = events.Last(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "format:stats");
        statsEvent["value"]?["attempts"]?.GetValue<int>().Should().Be(2);
        statsEvent["value"]?["retries"]?.GetValue<int>().Should().Be(1);
        statsEvent["value"]?["usedFallback"]?.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task AguiRunEndpoint_InPlaceSurfaceUpdate_TargetsExistingSurfaceIdWithoutSnapshot()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = Column([hdr])
            hdr = Heading("Hello Updated")
            </a2ui>
            """);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-update-1",
            ["runId"] = "run-update-1",
            ["messages"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "u0",
                    ["role"] = "user",
                    ["content"] = "Here is a surface I edited by hand in the JSON editor.",
                },
                new JsonObject
                {
                    ["id"] = "a0",
                    ["role"] = "assistant",
                    ["content"] = "",
                    ["toolCalls"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "tc-edited-1",
                            ["type"] = "function",
                            ["function"] = new JsonObject
                            {
                                ["name"] = "generate_a2ui",
                                ["arguments"] = """{"prompt":"edited"}""",
                            },
                        },
                    },
                },
                new JsonObject
                {
                    ["id"] = "a2ui:edited-abc123",
                    ["role"] = "activity",
                    ["activityType"] = "a2ui-surface",
                    ["content"] = new JsonObject
                    {
                        ["surfaceId"] = "edited-abc123",
                        ["target"] = "chat",
                        ["catalogId"] = PlaygroundCatalogId,
                        ["status"] = "ready",
                        ["operations"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["version"] = "1.0",
                                ["createSurface"] = new JsonObject
                                {
                                    ["surfaceId"] = "edited-abc123",
                                    ["catalogId"] = PlaygroundCatalogId,
                                    ["components"] = new JsonArray
                                    {
                                        new JsonObject { ["id"] = "root", ["component"] = "Column", ["children"] = new JsonArray("hdr") },
                                        new JsonObject { ["id"] = "hdr", ["component"] = "Heading", ["text"] = "Original" },
                                    },
                                },
                            },
                        },
                    },
                },
                new JsonObject
                {
                    ["id"] = "t0",
                    ["role"] = "tool",
                    ["toolCallId"] = "tc-edited-1",
                    ["content"] = """{"surface":{"surfaceId":"edited-abc123","components":[{"id":"root","component":"Column","children":["hdr"]},{"id":"hdr","component":"Heading","text":"Original"}],"data":{}}}""",
                },
                new JsonObject
                {
                    ["id"] = "u1",
                    ["role"] = "user",
                    ["content"] = "Make the title say Hello Updated",
                },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);

        // In-place update reopens and patches existing a2ui:edited-abc123 instead of creating a new snapshot
        events.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").Should().BeFalse();
        var deltas = events.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA").ToList();
        deltas.Should().NotBeEmpty();
        deltas.All(d => d["messageId"]?.GetValue<string>() == "a2ui:edited-abc123").Should().BeTrue();
    }

    [Fact]
    public async Task AguiRunEndpoint_ExpressFailsTwice_FallsBackToDirectJson()
    {
        var fakeLlm = new FakeStreamingChatClient();
        // Express attempt 1 fails
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = InvalidWidgetA()\n</a2ui>");
        // Express attempt 2 fails
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = InvalidWidgetB()\n</a2ui>");
        // DirectJson fallback succeeds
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
                    { "id": "hdr", "component": "Heading", "text": "Fallback JSON Succeeded" }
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
            ["threadId"] = "thread-fallback-1",
            ["runId"] = "run-fallback-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build something" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        fakeLlm.RecordedCalls.Should().HaveCount(3);

        var statsEvent = events.Last(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "format:stats");
        statsEvent["value"]?["format"]?.GetValue<string>().Should().Be("json");
        statsEvent["value"]?["attempts"]?.GetValue<int>().Should().Be(3);
        statsEvent["value"]?["usedFallback"]?.GetValue<bool>().Should().BeTrue();
        events.Any(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "validate" &&
            e["value"]?["fallbackTo"]?.GetValue<string>() == "json").Should().BeTrue();
        events.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").Should().BeTrue();
    }

    [Fact]
    public async Task AguiRunEndpoint_StopEndpoint_CancelsInFlightRun()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async IAsyncEnumerable<ChatResponseUpdate> HangingStream(
            IReadOnlyList<ChatMessage> _,
            [EnumeratorCancellation] CancellationToken ct)
        {
            started.TrySetResult();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "<a2ui>\n");
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
            }
            catch (OperationCanceledException)
            {
                cancelled.TrySetResult();
                throw;
            }
        }

        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueHandler(HangingStream);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-stop-1",
            ["runId"] = "run-stop-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Stream slowly" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var runTask = client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var stopResp = await client.PostAsync(
            "/api/agui/agent/default/stop/thread-stop-1",
            new StringContent("""{"runId":"run-stop-1"}""", Encoding.UTF8, "application/json"));
        stopResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var stopJson = JsonNode.Parse(await stopResp.Content.ReadAsStringAsync())!.AsObject();
        stopJson["stopped"]!.GetValue<bool>().Should().BeTrue();
        stopJson["interrupt"]?["code"]?.GetValue<string>().Should().Be("STOPPED");

        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));

        using var runResp = await runTask.WaitAsync(TimeSpan.FromSeconds(5));
        runResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private sealed class UnboundedLengthJsonContent : HttpContent
    {
        private readonly byte[] _utf8Bytes;

        public UnboundedLengthJsonContent(string json)
        {
            _utf8Bytes = Encoding.UTF8.GetBytes(json);
            Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json")
            {
                CharSet = "utf-8",
            };
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(_utf8Bytes, 0, _utf8Bytes.Length);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Fact]
    public async Task AguiStopEndpoint_EnforcesMaxBodyBytesAndAllowsEmptyAndValidBodies()
    {
        var fakeLlm = new FakeStreamingChatClient();
        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        // Empty body -> 200 OK
        var emptyResp = await client.PostAsync(
            "/api/agui/agent/default/stop/t-idle",
            new StringContent(string.Empty, Encoding.UTF8, "application/json"));
        emptyResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var emptyJson = JsonNode.Parse(await emptyResp.Content.ReadAsStringAsync())!.AsObject();
        emptyJson["stopped"]!.GetValue<bool>().Should().BeFalse();

        // Exactly 16 KiB valid {"runId":"..."} -> 200 OK
        const int maxBytes = 16 * 1024;
        const string prefix = "{\"runId\":\"";
        const string suffix = "\"}";
        var exactBody = prefix + new string('a', maxBytes - prefix.Length - suffix.Length) + suffix;
        Encoding.UTF8.GetByteCount(exactBody).Should().Be(maxBytes);

        var exactResp = await client.PostAsync(
            "/api/agui/agent/default/stop/t-idle",
            new StringContent(exactBody, Encoding.UTF8, "application/json"));
        exactResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Oversized with Content-Length (16 KiB + 1 byte) -> 413 Payload Too Large
        var overBody = prefix + new string('a', maxBytes + 1 - prefix.Length - suffix.Length) + suffix;
        Encoding.UTF8.GetByteCount(overBody).Should().Be(maxBytes + 1);

        var overLengthResp = await client.PostAsync(
            "/api/agui/agent/default/stop/t-idle",
            new StringContent(overBody, Encoding.UTF8, "application/json"));
        overLengthResp.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);

        // Oversized without Content-Length (streamed bytes exceed limit) -> 413 Payload Too Large
        var overStreamResp = await client.PostAsync(
            "/api/agui/agent/default/stop/t-idle",
            new UnboundedLengthJsonContent(overBody));
        overStreamResp.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task AguiRunEndpoint_FollowUpWithPriorActivityMessage_UpdatesSurfaceInPlace()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = Column([hdr])
            hdr = Heading("Revenue 2026")
            </a2ui>
            """);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-followup-1",
            ["runId"] = "run-followup-2",
            ["messages"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "u1",
                    ["role"] = "user",
                    ["content"] = "Show a revenue heading",
                },
                new JsonObject
                {
                    ["id"] = "a2ui:ui-99aabb",
                    ["role"] = "activity",
                    ["activityType"] = "a2ui-surface",
                    ["content"] = new JsonObject
                    {
                        ["surfaceId"] = "ui-99aabb",
                        ["target"] = "chat",
                        ["catalogId"] = PlaygroundCatalogId,
                        ["status"] = "ready",
                        ["operations"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["version"] = "1.0",
                                ["createSurface"] = new JsonObject
                                {
                                    ["surfaceId"] = "ui-99aabb",
                                    ["catalogId"] = PlaygroundCatalogId,
                                    ["components"] = new JsonArray
                                    {
                                        new JsonObject { ["id"] = "root", ["component"] = "Column", ["children"] = new JsonArray("hdr") },
                                        new JsonObject { ["id"] = "hdr", ["component"] = "Heading", ["text"] = "Revenue 2025" },
                                    },
                                },
                            },
                        },
                    },
                },
                new JsonObject
                {
                    ["id"] = "u2",
                    ["role"] = "user",
                    ["content"] = "Change the title to Revenue 2026",
                },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        events.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").Should().BeFalse();
        var deltas = events.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA").ToList();
        deltas.Should().NotBeEmpty();
        deltas.All(d => d["messageId"]?.GetValue<string>() == "a2ui:ui-99aabb").Should().BeTrue();
        fakeLlm.RecordedCalls[0].Last().Text.Should().Contain("Revenue 2025");
    }

    [Fact]
    public async Task AguiRunEndpoint_ExpressMode_ExpandsFlightCardAndProductCardMacrosServerSide()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            flight1 = FlightCard(airline="United", flightNumber="UA 863", from="SFO", to="SYD", fromCity="San Francisco", toCity="Sydney", depart="22:55", arrive="07:45", duration="14h 50m", stops=0, price="$1,240", cabin="Polaris", date="Tue, May 19", badge="Best value", onAction=Event("select_flight", {flight: "UA863"}))
            prod1 = ProductCard(name="Studio Headphones", price="$349", compareAt="$429", rating=4.8, reviews=1240, badge="Editor's pick", specs=["ANC", "40h battery"], onAction=Event("add_to_cart", {sku: "hp-1"}))
            root = Column([flight1, prod1], gap="md")
            </a2ui>
            """, chunkSize: 37);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-macro-express-1",
            ["runId"] = "run-macro-express-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Compare a flight and headphones" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var upsertedComponents = events
            .Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA")
            .SelectMany(e => e["patch"]!.AsArray().OfType<JsonObject>())
            .Where(p => p["path"]?.GetValue<string>() == "/operations/-")
            .Select(p => p["value"] as JsonObject)
            .Where(op => op?["updateComponents"] is JsonObject)
            .SelectMany(op => op!["updateComponents"]!["components"]!.AsArray().OfType<JsonObject>())
            .ToList();

        upsertedComponents.Should().NotBeEmpty();
        upsertedComponents.Any(c => c["component"]?.GetValue<string>() is "FlightCard" or "ProductCard").Should().BeFalse();

        var flightRoot = upsertedComponents.Last(c => c["id"]?.GetValue<string>() == "flight1");
        flightRoot["component"]!.GetValue<string>().Should().Be("Card");
        upsertedComponents.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("flight1__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Badge" &&
            c["label"]?.GetValue<string>() == "Nonstop").Should().BeTrue();
        upsertedComponents.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("flight1__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Caption" &&
            c["text"]?.GetValue<string>() == "UA 863  ·  Polaris").Should().BeTrue();

        var prodRoot = upsertedComponents.Last(c => c["id"]?.GetValue<string>() == "prod1");
        prodRoot["component"]!.GetValue<string>().Should().Be("Card");
        upsertedComponents.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("prod1__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Text" &&
            c["text"]?.GetValue<string>() == "4.8").Should().BeTrue();
        upsertedComponents.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("prod1__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Caption" &&
            c["text"]?.GetValue<string>() == "(1,240 reviews)").Should().BeTrue();
        upsertedComponents.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("prod1__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "List").Should().BeTrue();

        var macroEvents = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["value"]?["stage"]?.GetValue<string>() == "macro")
            .Select(e => e["value"]!)
            .ToList();
        macroEvents.Should().HaveCount(2);
        macroEvents.Should().Contain(m => m["id"]!.GetValue<string>() == "flight1" && m["macro"]!.GetValue<string>() == "FlightCard" && m["components"]!.GetValue<int>() > 1);
        macroEvents.Should().Contain(m => m["id"]!.GetValue<string>() == "prod1" && m["macro"]!.GetValue<string>() == "ProductCard" && m["components"]!.GetValue<int>() > 1);

        var statsEvent = events.Last(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "format:stats");
        statsEvent["value"]?["macros"]?.GetValue<int>().Should().Be(2);
    }

    [Fact]
    public async Task AguiRunEndpoint_DirectJsonMode_ExpandsDynamicBoundFlightCardMacro()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply($$"""
            <a2ui-json>
            [
              {
                "version": "1.0",
                "createSurface": {
                  "surfaceId": "dyn-flight",
                  "catalogId": "{{PlaygroundCatalogId}}"
                }
              },
              {
                "version": "1.0",
                "updateComponents": {
                  "surfaceId": "dyn-flight",
                  "components": [
                    { "id": "root", "component": "Column", "children": ["flight_dyn"] },
                    {
                      "id": "flight_dyn",
                      "component": "FlightCard",
                      "airline": { "@path": "/flight/airline" },
                      "flightNumber": { "@path": "/flight/number" },
                      "cabin": "Business",
                      "from": "SFO",
                      "to": "NRT",
                      "depart": "11:15",
                      "arrive": "15:20",
                      "stops": { "@path": "/flight/stops" }
                    }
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
            ["threadId"] = "thread-macro-json-1",
            ["runId"] = "run-macro-json-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Show bound flight" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "json" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var upsertedComponents = events
            .Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA")
            .SelectMany(e => e["patch"]!.AsArray().OfType<JsonObject>())
            .Where(p => p["path"]?.GetValue<string>() == "/operations/-")
            .Select(p => p["value"] as JsonObject)
            .Where(op => op?["updateComponents"] is JsonObject)
            .SelectMany(op => op!["updateComponents"]!["components"]!.AsArray().OfType<JsonObject>())
            .ToList();

        upsertedComponents.Any(c => c["component"]?.GetValue<string>() == "FlightCard").Should().BeFalse();
        upsertedComponents.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("flight_dyn__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Badge" &&
            c["label"] is JsonObject lbl &&
            lbl["@call"]?.GetValue<string>() == "calc").Should().BeTrue();
        upsertedComponents.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("flight_dyn__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Caption" &&
            c["text"] is JsonObject txt &&
            txt["@call"]?.GetValue<string>() == "formatString" &&
            txt["args"]?["value"]?.GetValue<string>() == "${/flight/number}  ·  Business").Should().BeTrue();

        var macroEvent = events.FirstOrDefault(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "macro");
        macroEvent.Should().NotBeNull();
        macroEvent!["value"]?["id"]?.GetValue<string>().Should().Be("flight_dyn");
        macroEvent["value"]?["expandedIds"]?.AsArray().Count.Should().BeGreaterThan(1);

        var statsEvent = events.Last(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "format:stats");
        statsEvent["value"]?["macros"]?.GetValue<int>().Should().Be(1);
    }

    [Fact]
    public async Task CatalogEndpoint_ReturnsPlaygroundAndBundledCatalogsWithPromptSnippets()
    {
        var fakeLlm = new FakeStreamingChatClient();
        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var resp = await client.GetAsync("/api/catalog");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        resp.Headers.CacheControl?.NoStore.Should().BeTrue();

        var body = JsonNode.Parse(await resp.Content.ReadAsStringAsync())!.AsObject();
        body["activeCatalogId"]!.GetValue<string>().Should().Be(PlaygroundCatalogId);

        var catalogs = body["catalogs"]!.AsArray().OfType<JsonObject>().ToList();
        catalogs.Should().HaveCount(5);

        var inference = catalogs.Single(c => c["id"]!.GetValue<string>() == "playground-inference");
        inference["componentCount"]!.GetValue<int>().Should().Be(124);
        inference["macroCount"]!.GetValue<int>().Should().Be(2);
        inference["prunedComponents"]!.AsArray().Select(n => n!.GetValue<string>()).Should().Contain("WeatherReport");
        inference["prompts"]?["express"]?["chars"]?.GetValue<int>().Should().BeGreaterThan(100);
        inference["prompts"]?["express"]?["snippet"]?.GetValue<string>().Should().Contain("FlightCard");
        inference["prompts"]?["express"]?["snippet"]?.GetValue<string>().Should().Contain("GraphView");
        inference["prompts"]?["json"]?["chars"]?.GetValue<int>().Should().BeGreaterThan(100);

        var transport = catalogs.Single(c => c["id"]!.GetValue<string>() == "playground-transport");
        transport["componentCount"]!.GetValue<int>().Should().Be(122);
        transport["macroCount"]!.GetValue<int>().Should().Be(0);

        catalogs.Should().Contain(c => c["id"]!.GetValue<string>() == "code-analyzer-inference");
        catalogs.Should().Contain(c => c["id"]!.GetValue<string>() == "code-analyzer-transport");

        var basic = catalogs.Single(c => c["id"]!.GetValue<string>() == "basic-v10");
        basic["componentCount"]!.GetValue<int>().Should().BeGreaterThan(10);
    }

    [Fact]
    public async Task GraphViewSurface_DecompilesViaExpressAndFormatsViaCSharpEndpoints()
    {
        var fakeLlm = new FakeStreamingChatClient();
        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var payload = new JsonObject
        {
            ["ops"] = new JsonArray
            {
                new JsonObject
                {
                    ["version"] = "1.0",
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "graph-demo",
                        ["catalogId"] = PlaygroundCatalogId,
                        ["dataModel"] = new JsonObject
                        {
                            ["graph"] = new JsonObject { ["selected"] = "bus" },
                        },
                        ["components"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["id"] = "root",
                                ["component"] = "GraphView",
                                ["title"] = "Service Topology",
                                ["layout"] = "layered",
                                ["direction"] = "LR",
                                ["selectedNode"] = new JsonObject { ["@path"] = "/graph/selected" },
                                ["actionLabel"] = "Inspect service",
                                ["nodes"] = new JsonArray
                                {
                                    new JsonObject { ["id"] = "api", ["label"] = "API Gateway", ["group"] = "Edge", ["shape"] = "pill" },
                                    new JsonObject { ["id"] = "bus", ["label"] = "Event Bus", ["group"] = "Infra", ["shape"] = "diamond" },
                                },
                                ["edges"] = new JsonArray
                                {
                                    new JsonObject { ["source"] = "api", ["target"] = "bus", ["label"] = "OrderPlaced" },
                                },
                                ["onAction"] = new JsonObject
                                {
                                    ["event"] = new JsonObject
                                    {
                                        ["name"] = "inspect_service",
                                        ["context"] = new JsonObject
                                        {
                                            ["nodeId"] = new JsonObject { ["@path"] = "/graph/selected" },
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
            },
        };

        var expressResp = await client.PostAsync(
            "/api/express",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));
        expressResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var expressBody = JsonNode.Parse(await expressResp.Content.ReadAsStringAsync())!.AsObject();
        var express = expressBody["express"]!.GetValue<string>();
        express.Should().Contain("GraphView(");
        express.Should().Contain("Service Topology");
        express.Should().Contain("Event(\"inspect_service\"");

        var csharpResp = await client.PostAsync(
            "/api/csharp",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));
        csharpResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var csharpBody = JsonNode.Parse(await csharpResp.Content.ReadAsStringAsync())!.AsObject();
        var code = csharpBody["code"]!.GetValue<string>();
        code.Should().Contain("PlaygroundCatalog.GraphView(");
        code.Should().Contain("PlaygroundCatalog.Path(\"/graph/selected\")");
        code.Should().Contain("PlaygroundCatalog.Event(\"inspect_service\"");
    }

    [Fact]
    public async Task CSharpEndpoint_FormatsSurfaceOperationsAsPlaygroundCatalogBuilder()
    {
        var fakeLlm = new FakeStreamingChatClient();
        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var payload = new JsonObject
        {
            ["ops"] = new JsonArray
            {
                new JsonObject
                {
                    ["version"] = "1.0",
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "rev-dash",
                        ["catalogId"] = PlaygroundCatalogId,
                        ["dataModel"] = new JsonObject
                        {
                            ["metrics"] = new JsonObject { ["revenue"] = "$4.2M" },
                        },
                        ["components"] = new JsonArray
                        {
                            new JsonObject { ["id"] = "hdr", ["component"] = "Heading", ["text"] = "Revenue" },
                            new JsonObject
                            {
                                ["id"] = "stat1",
                                ["component"] = "Stat",
                                ["label"] = "ARR",
                                ["value"] = new JsonObject { ["@path"] = "/metrics/revenue" },
                            },
                            new JsonObject
                            {
                                ["id"] = "act",
                                ["component"] = "Button",
                                ["label"] = "Export",
                                ["onClick"] = new JsonObject
                                {
                                    ["event"] = new JsonObject
                                    {
                                        ["name"] = "export_report",
                                        ["context"] = new JsonObject { ["quarter"] = "Q4" },
                                    },
                                },
                            },
                            new JsonObject
                            {
                                ["id"] = "root",
                                ["component"] = "Column",
                                ["gap"] = "md",
                                ["children"] = new JsonArray("hdr", "stat1", "act"),
                            },
                        },
                    },
                },
            },
        };

        var resp = await client.PostAsync(
            "/api/csharp",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = JsonNode.Parse(await resp.Content.ReadAsStringAsync())!.AsObject();
        body["surfaceId"]!.GetValue<string>().Should().Be("rev-dash");
        body["componentCount"]!.GetValue<int>().Should().Be(4);
        var code = body["code"]!.GetValue<string>();
        code.Should().Contain("PlaygroundCatalog.Column(");
        code.Should().Contain("PlaygroundCatalog.Heading(");
        code.Should().Contain("PlaygroundCatalog.Path(\"/metrics/revenue\")");
        code.Should().Contain("PlaygroundCatalog.Event(\"export_report\"");
        code.Should().Contain("PlaygroundCatalog.BuildSurfaceMessages(\"rev-dash\", root, dataModel: dataModel)");

        var badResp = await client.PostAsync(
            "/api/csharp",
            new StringContent("""{"ops":[]}""", Encoding.UTF8, "application/json"));
        badResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AguiRunEndpoint_WithA2uiAction_EmitsUserActionPipelineEvent()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = Column([hdr])
            hdr = Heading("Selection Confirmed")
            </a2ui>
            """);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-action-1",
            ["runId"] = "run-action-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Select flight UA863" },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["format"] = "express",
                ["a2ui"] = new JsonObject
                {
                    ["action"] = new JsonObject
                    {
                        ["name"] = "select_flight",
                        ["surfaceId"] = "ui-flight-1",
                        ["sourceComponentId"] = "btn_select",
                        ["context"] = new JsonObject { ["flight"] = "UA863" },
                    },
                },
            },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var actionEvent = events.FirstOrDefault(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "user:action");
        actionEvent.Should().NotBeNull();
        actionEvent!["value"]?["name"]?.GetValue<string>().Should().Be("select_flight");
        actionEvent["value"]?["surfaceId"]?.GetValue<string>().Should().Be("ui-flight-1");
        actionEvent["value"]?["sourceComponentId"]?.GetValue<string>().Should().Be("btn_select");
        actionEvent["value"]?["context"]?["flight"]?.GetValue<string>().Should().Be("UA863");
    }

    private sealed class ProductionPlaygroundFactory(string staticRootPath)
        : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("OPENAI_ENDPOINT", "https://example.invalid/v1");
            builder.UseSetting("OPENAI_MODEL", "gpt-static-test");
            builder.UseSetting("OPENAI_API_KEY", "test-key");
            // Production must use the static export even if proxy mode is requested.
            builder.UseSetting("PLAYGROUND_FRONTEND_MODE", "proxy");
            builder.UseSetting("PLAYGROUND_STATIC_PATH", staticRootPath);
            builder.UseSetting("CODE_ANALYZER_ENABLED", "false");
            builder.UseSetting("MCP_APPS_DEMO_ENABLED", "false");
            builder.UseSetting("PLAYGROUND_MCP_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-pg-prod-test-{Guid.NewGuid():N}", "mcp.json"));
            builder.UseSetting("PLAYGROUND_PROVIDERS_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-pg-prod-test-{Guid.NewGuid():N}", "providers.json"));
            builder.UseSetting("PLAYGROUND_MCP_ALLOW_STDIO", "false");
        }
    }

    [Fact]
    public async Task NonDevelopmentFrontendMode_AlwaysUsesStaticExport()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "a2ui-playground-static-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "components"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "start", "__next.start"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "components", "Button", "__next.components", "$d$name"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "_next", "static"));

        try
        {
            await File.WriteAllTextAsync(Path.Combine(tempRoot, "index.html"), "<html><body>home-page</body></html>");
            await File.WriteAllTextAsync(Path.Combine(tempRoot, "start.html"), "<html><body>start-page</body></html>");
            await File.WriteAllTextAsync(Path.Combine(tempRoot, "watch.html"), "<html><body>watch-page</body></html>");
            await File.WriteAllTextAsync(Path.Combine(tempRoot, "components", "Button.html"), "<html><body>button-doc</body></html>");
            await File.WriteAllTextAsync(Path.Combine(tempRoot, "start", "__next.start", "__PAGE__.txt"), "start-rsc-payload");
            await File.WriteAllTextAsync(Path.Combine(tempRoot, "components", "Button", "__next.components", "$d$name", "__PAGE__.txt"), "button-rsc-payload");
            await File.WriteAllTextAsync(Path.Combine(tempRoot, "404.html"), "<html><body>not-found-page</body></html>");
            await File.WriteAllTextAsync(Path.Combine(tempRoot, "_next", "static", "app.js"), "console.log('ok');");

            using var factory = new ProductionPlaygroundFactory(tempRoot);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            });

            var homeResp = await client.GetAsync("/");
            homeResp.StatusCode.Should().Be(HttpStatusCode.OK);
            (await homeResp.Content.ReadAsStringAsync()).Should().Contain("home-page");
            homeResp.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
            homeResp.Headers.GetValues("Content-Security-Policy").Should().Contain("frame-ancestors 'self'");

            var startResp = await client.GetAsync("/start");
            startResp.StatusCode.Should().Be(HttpStatusCode.OK);
            (await startResp.Content.ReadAsStringAsync()).Should().Contain("start-page");

            var componentResp = await client.GetAsync("/components/Button");
            componentResp.StatusCode.Should().Be(HttpStatusCode.OK);
            (await componentResp.Content.ReadAsStringAsync()).Should().Contain("button-doc");

            // Next.js 16 dot-flattened RSC prefetch paths rewrite cleanly to nested static export files.
            var startRscResp = await client.GetAsync("/start/__next.start.__PAGE__.txt?_rsc=abc123");
            startRscResp.StatusCode.Should().Be(HttpStatusCode.OK);
            (await startRscResp.Content.ReadAsStringAsync()).Should().Contain("start-rsc-payload");

            var buttonRscResp = await client.GetAsync("/components/Button/__next.components.$d$name.__PAGE__.txt?_rsc=xyz789");
            buttonRscResp.StatusCode.Should().Be(HttpStatusCode.OK);
            (await buttonRscResp.Content.ReadAsStringAsync()).Should().Contain("button-rsc-payload");

            var buildRedirectResp = await client.GetAsync("/build");
            buildRedirectResp.StatusCode.Should().Be(HttpStatusCode.MovedPermanently);
            buildRedirectResp.Headers.Location?.OriginalString.Should().Be("/watch");

            var assetResp = await client.GetAsync("/_next/static/app.js");
            assetResp.StatusCode.Should().Be(HttpStatusCode.OK);
            (await assetResp.Content.ReadAsStringAsync()).Should().Contain("console.log('ok')");

            var missingPageResp = await client.GetAsync("/does-not-exist");
            missingPageResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await missingPageResp.Content.ReadAsStringAsync()).Should().Contain("not-found-page");

            var missingApiResp = await client.GetAsync("/api/does-not-exist");
            missingApiResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await missingApiResp.Content.ReadAsStringAsync()).Should().BeEmpty();

            var modelsResp = await client.GetAsync("/api/models");
            modelsResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var modelsJson = JsonNode.Parse(await modelsResp.Content.ReadAsStringAsync())!.AsObject();
            modelsJson["defaultModel"]!.GetValue<string>().Should().Be("gpt-static-test");

            var catalogResp = await client.GetAsync("/api/catalog");
            catalogResp.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task AguiRunEndpoint_EmitsPerSpanTimingsAndTraceIdScopedToRun()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            flight1 = FlightCard(airline="United", flightNumber="UA 863", from="SFO", to="SYD", fromCity="San Francisco", toCity="Sydney", depart="22:55", arrive="07:45", duration="14h 50m", stops=0, price="$1,240", cabin="Polaris", date="Tue, May 19")
            root = Column([flight1], gap="md")
            </a2ui>
            """, chunkSize: 29);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        // Trigger an unrelated /api/express decompile first to confirm spans remain scoped to the AG-UI run trace.
        var expressPayload = new JsonObject
        {
            ["ops"] = new JsonArray
            {
                new JsonObject
                {
                    ["version"] = "1.0",
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "unrelated-surface",
                        ["catalogId"] = PlaygroundCatalogId,
                        ["components"] = new JsonArray
                        {
                            new JsonObject { ["id"] = "root", ["component"] = "Column", ["children"] = new JsonArray("hdr") },
                            new JsonObject { ["id"] = "hdr", ["component"] = "Heading", ["text"] = "Other Request" },
                        },
                    },
                },
            },
        };
        var expressResp = await client.PostAsync(
            "/api/express",
            new StringContent(expressPayload.ToJsonString(), Encoding.UTF8, "application/json"));
        expressResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-spans-1",
            ["runId"] = "run-spans-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Show SFO to SYD flight" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var pipelineEvents = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["name"]?.GetValue<string>() == "a2ui.pipeline")
            .Select(e => e["value"]!.AsObject())
            .ToList();

        var runStart = pipelineEvents.First(v => v["stage"]?.GetValue<string>() == "run:start");
        var runStartTraceId = runStart["traceId"]?.GetValue<string>();
        runStartTraceId.Should().NotBeNullOrWhiteSpace();
        runStartTraceId!.Length.Should().Be(32);
        runStart.ContainsKey("traceUrl").Should().BeFalse();

        var spansIndex = pipelineEvents.FindIndex(v => v["stage"]?.GetValue<string>() == "spans");
        var doneIndex = pipelineEvents.FindIndex(v => v["stage"]?.GetValue<string>() == "done");
        spansIndex.Should().BeGreaterThan(0);
        doneIndex.Should().BeGreaterThan(spansIndex);

        var spansEvent = pipelineEvents[spansIndex];
        spansEvent["source"]?.GetValue<string>().Should().Be("Surfacekraft.A2ui.AgentSdk");
        spansEvent["traceId"]?.GetValue<string>().Should().Be(runStartTraceId);
        spansEvent.ContainsKey("traceUrl").Should().BeFalse();

        var stages = spansEvent["spans"]!.AsArray().OfType<JsonObject>()
            .ToDictionary(s => s["name"]!.GetValue<string>(), s => s);

        stages.Keys.Should().Contain(["a2ui.stream", "a2ui.macro.expand", "a2ui.decompile", "a2ui.processor.create", "a2ui.chat"]);
        stages["a2ui.decompile"]["count"]!.GetValue<int>().Should().Be(1);
        stages["a2ui.macro.expand"]["count"]!.GetValue<int>().Should().BeGreaterThanOrEqualTo(1);

        foreach (var stage in stages.Values)
        {
            stage["durationMs"]!.GetValue<double>().Should().BeGreaterThanOrEqualTo(0);
            stage["maxMs"]!.GetValue<double>().Should().BeGreaterThanOrEqualTo(0);
            stage["errors"]!.GetValue<int>().Should().Be(0);
        }
    }

    [Fact]
    public async Task AguiRunEndpoint_DirectJsonMode_CapturesSpanTimings()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply($$"""
            <a2ui-json>
            [
              {
                "version": "1.0",
                "createSurface": {
                  "surfaceId": "json-spans",
                  "catalogId": "{{PlaygroundCatalogId}}"
                }
              },
              {
                "version": "1.0",
                "updateComponents": {
                  "surfaceId": "json-spans",
                  "components": [
                    { "id": "root", "component": "Column", "children": ["hdr"] },
                    { "id": "hdr", "component": "Heading", "text": "Validated JSON" }
                  ]
                }
              }
            ]
            </a2ui-json>
            """, chunkSize: 31);

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-spans-json-1",
            ["runId"] = "run-spans-json-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build JSON surface" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "json" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var spansEvent = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["value"]?["stage"]?.GetValue<string>() == "spans")
            .Select(e => e["value"]!.AsObject())
            .Single();

        var stages = spansEvent["spans"]!.AsArray().OfType<JsonObject>()
            .ToDictionary(s => s["name"]!.GetValue<string>(), s => s);

        stages.Keys.Should().Contain(["a2ui.stream", "a2ui.macro.expand", "a2ui.decompile", "a2ui.processor.create", "a2ui.chat"]);
        foreach (var stage in stages.Values)
        {
            stage["count"]!.GetValue<int>().Should().BeGreaterThanOrEqualTo(1);
            stage["durationMs"]!.GetValue<double>().Should().BeGreaterThanOrEqualTo(0);
            stage["errors"]!.GetValue<int>().Should().Be(0);
        }
    }

    [Fact]
    public async Task AguiRunEndpoint_InRunA2uiValidator_CapturesValidateSpanAndExcludesUnrelatedTraces()
    {
        var fakeLlm = new FakeStreamingChatClient();
        using var factory = new PlaygroundFactory(fakeLlm);
        var validator = new A2uiValidator(factory.Services.GetRequiredService<CatalogService>().Catalog);

        var validPayload = new JsonArray
        {
            new JsonObject
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "val-surface",
                    ["catalogId"] = PlaygroundCatalogId,
                },
            },
            new JsonObject
            {
                ["version"] = "1.0",
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = "val-surface",
                    ["components"] = new JsonArray
                    {
                        new JsonObject { ["id"] = "root", ["component"] = "Column", ["children"] = new JsonArray("hdr") },
                        new JsonObject { ["id"] = "hdr", ["component"] = "Heading", ["text"] = "Validated" },
                    },
                },
            },
        };

        var invalidPayload = new JsonObject
        {
            ["version"] = "1.0",
            ["updateComponents"] = new JsonObject
            {
                ["surfaceId"] = "val-surface",
                ["components"] = new JsonArray
                {
                    new JsonObject { ["id"] = "root", ["component"] = "BogusWidget" },
                },
            },
        };

        // Run A2uiValidator outside the HTTP request trace first; its span must not appear in the run summary.
        using (var preRunActivity = new Activity("pre.run.unrelated").Start())
        {
            validator.Validate(validPayload);
        }

        async IAsyncEnumerable<ChatResponseUpdate> StreamWithValidateAsync(
            IReadOnlyList<ChatMessage> _,
            [EnumeratorCancellation] CancellationToken ct)
        {
            validator.Validate(validPayload);
            try
            {
                validator.Validate(invalidPayload);
            }
            catch (InvalidOperationException)
            {
                // Expected failure recorded onto the in-run a2ui.validate span.
            }

            // Emit a validate span on a completely detached root Activity during the run; it must stay excluded.
            var saved = Activity.Current;
            Activity.Current = null;
            try
            {
                using var detachedActivity = new Activity("detached.unrelated").Start();
                validator.Validate(validPayload);
            }
            finally
            {
                Activity.Current = saved;
            }

            yield return new ChatResponseUpdate(
                ChatRole.Assistant,
                "<a2ui>\nroot = Column([hdr])\nhdr = Heading(\"Done\")\n</a2ui>");
            await Task.Yield();
        }

        fakeLlm.EnqueueHandler(StreamWithValidateAsync);

        using var client = factory.CreateClient();
        var runInput = new JsonObject
        {
            ["threadId"] = "thread-validate-span-1",
            ["runId"] = "run-validate-span-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Validate span test" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var spansEvent = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["value"]?["stage"]?.GetValue<string>() == "spans")
            .Select(e => e["value"]!.AsObject())
            .Single();

        var spanNames = spansEvent["spans"]!.AsArray().OfType<JsonObject>()
            .Select(s => s["name"]!.GetValue<string>())
            .ToList();
        spanNames.Should().ContainInOrder("a2ui.stream", "a2ui.validate", "a2ui.decompile", "a2ui.chat");

        var validateStage = spansEvent["spans"]!.AsArray().OfType<JsonObject>()
            .Single(s => s["name"]!.GetValue<string>() == "a2ui.validate");
        validateStage["count"]!.GetValue<int>().Should().Be(2);
        validateStage["errors"]!.GetValue<int>().Should().Be(1);
    }

    [Fact]
    public async Task AguiRunEndpoint_AllAttemptsFail_StillEmitsSpansEvent()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = InvalidWidgetA()\n</a2ui>");
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = InvalidWidgetB()\n</a2ui>");
        fakeLlm.EnqueueTextReply("<a2ui-json>{not valid json A</a2ui-json>");
        fakeLlm.EnqueueTextReply("<a2ui-json>{not valid json B</a2ui-json>");

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-spans-fail-1",
            ["runId"] = "run-spans-fail-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Fail every attempt" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var pipelineEvents = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["name"]?.GetValue<string>() == "a2ui.pipeline")
            .Select(e => e["value"]!.AsObject())
            .ToList();

        var errorIndex = pipelineEvents.FindIndex(v => v["stage"]?.GetValue<string>() == "error");
        var spansIndex = pipelineEvents.FindIndex(v => v["stage"]?.GetValue<string>() == "spans");
        var doneIndex = pipelineEvents.FindIndex(v => v["stage"]?.GetValue<string>() == "done");
        errorIndex.Should().BeGreaterThan(0);
        spansIndex.Should().BeGreaterThan(errorIndex);
        doneIndex.Should().BeGreaterThan(spansIndex);

        var stages = pipelineEvents[spansIndex]["spans"]!.AsArray().OfType<JsonObject>()
            .ToDictionary(s => s["name"]!.GetValue<string>(), s => s);

        stages.Keys.Should().Contain(["a2ui.stream", "a2ui.parse", "a2ui.chat"]);
        stages["a2ui.parse"]["errors"]!.GetValue<int>().Should().BeGreaterThanOrEqualTo(1);
        stages["a2ui.chat"]["errors"]!.GetValue<int>().Should().Be(1);
    }

    [Fact]
    public async Task AguiRunEndpoint_ExpressCompileError_CapturesParseSpanAndErrorStatus()
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = BogusWidget()\n</a2ui>");
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = Column([hdr])\nhdr = Heading(\"Fixed\")\n</a2ui>");

        using var factory = new PlaygroundFactory(fakeLlm);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-spans-retry-1",
            ["runId"] = "run-spans-retry-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build heading" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var spansEvent = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["value"]?["stage"]?.GetValue<string>() == "spans")
            .Select(e => e["value"]!.AsObject())
            .Single();

        var stages = spansEvent["spans"]!.AsArray().OfType<JsonObject>()
            .ToDictionary(s => s["name"]!.GetValue<string>(), s => s);

        stages.Keys.Should().Contain("a2ui.parse");
        stages["a2ui.parse"]["errors"]!.GetValue<int>().Should().BeGreaterThanOrEqualTo(1);
        stages["a2ui.stream"]["count"]!.GetValue<int>().Should().Be(2);
    }

    [Theory]
    [InlineData("https://localhost:17100/", "https://localhost:17100/traces/detail/")]
    [InlineData("http://localhost:15100", "http://localhost:15100/traces/detail/")]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("not-a-valid-url", null)]
    public async Task AguiRunEndpoint_WithAspireDashboardUrlConfigured_EmitsExpectedTraceLink(
        string configuredDashboardUrl,
        string? expectedPrefix)
    {
        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueTextReply("<a2ui>\nroot = Column([hdr])\nhdr = Heading(\"Traced\")\n</a2ui>");

        using var factory = new PlaygroundFactory(fakeLlm, aspireDashboardUrl: configuredDashboardUrl);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-aspire-link-1",
            ["runId"] = "run-aspire-link-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Trace me" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var runStart = events.First(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "run:start")["value"]!.AsObject();
        var spans = events.First(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["stage"]?.GetValue<string>() == "spans")["value"]!.AsObject();

        var traceId = spans["traceId"]!.GetValue<string>();
        if (expectedPrefix is null)
        {
            runStart.ContainsKey("traceUrl").Should().BeFalse();
            spans.ContainsKey("traceUrl").Should().BeFalse();
        }
        else
        {
            var expectedUrl = expectedPrefix + traceId;
            runStart["traceUrl"]?.GetValue<string>().Should().Be(expectedUrl);
            spans["traceUrl"]?.GetValue<string>().Should().Be(expectedUrl);
        }
    }
}
