using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using AwesomeAssertions;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.Hosting.CopilotKit.Tests;

public sealed class CopilotKitHostingTests
{
    private sealed class FakeStreamingChatClient : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _handlers = new();

        public void EnqueueTextReply(string reply, int chunkSize = 20)
        {
            _handlers.Enqueue((_, ct) => StreamChunks(reply, chunkSize, ct));
        }

        public void EnqueueHandler(
            Func<IReadOnlyList<ChatMessage>, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> handler)
        {
            _handlers.Enqueue(handler);
        }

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
            var list = messages.ToList();
            if (_handlers.Count == 0)
            {
                throw new InvalidOperationException("No fake reply queued.");
            }

            return _handlers.Dequeue()(list, cancellationToken);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }

        private static async IAsyncEnumerable<ChatResponseUpdate> StreamChunks(
            string reply,
            int chunkSize,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            for (var i = 0; i < reply.Length; i += chunkSize)
            {
                ct.ThrowIfCancellationRequested();
                yield return new ChatResponseUpdate(ChatRole.Assistant, reply.Substring(i, Math.Min(chunkSize, reply.Length - i)));
                await Task.Yield();
            }
        }
    }

    private static async Task<(WebApplication App, HttpClient Client, A2uiCatalog Catalog)> CreateCopilotKitHostAsync(
        FakeStreamingChatClient fakeChatClient)
    {
        var catalog = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var config = new CatalogConfig(catalog);
        var generator = new A2uiGenerator([config]);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddA2uiCopilotKitHosting();

        builder.Services.AddSingleton<IChatClient>(_ => fakeChatClient
            .AsBuilder()
            .UseA2ui(generator)
            .Build());

        builder.Services.AddSingleton(sp => new A2uiAguiAgent(
            sp.GetRequiredService<IChatClient>(),
            new A2uiAguiAgentOptions
            {
                Name = "default",
                Description = "CopilotKit Test Agent",
                Catalog = catalog,
            }.UseCopilotKit(),
            sp.GetRequiredService<ActiveRunRegistry>(),
            sp.GetRequiredService<ILoggerFactory>()));

        var app = builder.Build();
        app.UseAguiActivityMessageCompatibility("/api/copilotkit/agent/default/run");
        app.MapAGUIServer(
            "/api/copilotkit/agent/default/run",
            (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());
        app.MapCopilotKitRuntimeEndpoints();

        await app.StartAsync();
        return (app, app.GetTestClient(), catalog);
    }

    private static async Task<List<JsonObject>> ParseSseEventsAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var raw = await response.Content.ReadAsStringAsync();
        var events = new List<JsonObject>();
        foreach (var line in raw.Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("data:", StringComparison.Ordinal)) continue;
            var json = trimmed["data:".Length..].Trim();
            if (json.Length == 0 || json == "[DONE]") continue;
            if (JsonNode.Parse(json) is JsonObject obj) events.Add(obj);
        }

        return events;
    }

    [Fact]
    public void CopilotKitSurfaceEnvelope_ConfiguresGenerativeUiSurfaceConventions()
    {
        var options = CopilotKitSurfaceEnvelope.CreateOptions();
        options.ActivityType.Should().Be("generative-ui-surface");
        options.MessageIdPrefix.Should().Be("genui:");
        options.OperationsPropertyName.Should().Be(A2uiSurfaceEnvelopeOptions.DefaultOperationsPropertyName);
        options.Target.Should().Be("chat");
        options.IncludeRejectedArray.Should().BeTrue();
        options.FormatMessageId("abc").Should().Be("genui:abc");

        var agentOptions = new A2uiAguiAgentOptions().UseCopilotKit();
        agentOptions.Envelope.OperationsPropertyName = "a2ui_operations";
        var historyPayload = JsonDocument.Parse("""
            {
              "threadId": "ck-t",
              "runId": "ck-r",
              "messages": [
                {
                  "id": "genui:surf-ck",
                  "role": "activity",
                  "activityType": "generative-ui-surface",
                  "content": {
                    "surfaceId": "surf-ck",
                    "a2ui_operations": [
                      {
                        "version": "1.0",
                        "createSurface": {
                          "surfaceId": "surf-ck",
                          "catalogId": "cat-1",
                          "components": [{ "id": "root", "component": "Text", "text": "Hi" }]
                        }
                      }
                    ]
                  }
                }
              ]
            }
            """);
        var runInput = JsonSerializer.Deserialize<global::AGUI.Abstractions.RunAgentInput>(historyPayload.RootElement.GetRawText());
        var resolved = agentOptions.PriorSurfaceResolver!(runInput, "Update it");
        resolved.Should().NotBeNull();
        resolved!.SurfaceId.Should().Be("surf-ck");
    }

    [Fact]
    public void CopilotKitConversationHelper_ResolvesActionAndDirectSurfaceIds()
    {
        using var actionDoc = JsonDocument.Parse("""
            {
              "copilotkit": {
                "ui": {
                  "action": {
                    "surfaceId": "surf-action-1"
                  }
                }
              }
            }
            """);
        CopilotKitConversationHelper.ResolveActionSurfaceId(actionDoc.RootElement)
            .Should().Be("surf-action-1");

        using var directDoc = JsonDocument.Parse("""
            {
              "copilotkit": {
                "ui": {
                  "surfaceId": "surf-direct-2"
                }
              }
            }
            """);
        CopilotKitConversationHelper.ResolveActionSurfaceId(directDoc.RootElement)
            .Should().Be("surf-direct-2");
    }

    [Fact]
    public async Task CopilotKitHost_UseCopilotKit_StreamsGenerativeUiSurfaceAndUpdatesInPlaceViaActionTarget()
    {
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("""
            <a2ui>
            root = Text("Initial")
            </a2ui>
            """);
        fake.EnqueueTextReply("""
            <a2ui>
            root = Text("Updated via action")
            </a2ui>
            """);

        var (app, client, catalog) = await CreateCopilotKitHostAsync(fake);
        await using var _ = app;
        using var __ = client;

        // First turn creates a CopilotKit generative-ui-surface snapshot
        var turn1 = new JsonObject
        {
            ["threadId"] = "ck-thread-1",
            ["runId"] = "ck-run-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Show text" },
            },
        };

        var resp1 = await client.PostAsync(
            "/api/copilotkit/agent/default/run",
            new StringContent(turn1.ToJsonString(), Encoding.UTF8, "application/json"));
        var events1 = await ParseSseEventsAsync(resp1);

        var snapshot = events1.Single(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT");
        snapshot["activityType"]!.GetValue<string>().Should().Be("generative-ui-surface");
        snapshot["messageId"]!.GetValue<string>().Should().StartWith("genui:");
        snapshot["content"]!["target"]!.GetValue<string>().Should().Be("chat");
        snapshot["content"]!["rejected"]!.AsArray().Should().BeEmpty();

        // Second turn targets surf-target via forwardedProps.copilotkit.ui.action.surfaceId
        var turn2 = new JsonObject
        {
            ["threadId"] = "ck-thread-1",
            ["runId"] = "ck-run-2",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Show text" },
                new JsonObject
                {
                    ["id"] = "genui:surf-target",
                    ["role"] = "activity",
                    ["activityType"] = "generative-ui-surface",
                    ["content"] = new JsonObject
                    {
                        ["surfaceId"] = "surf-target",
                        ["target"] = "chat",
                        ["catalogId"] = catalog.CatalogId,
                        ["status"] = "ready",
                        ["operations"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["version"] = "1.0",
                                ["createSurface"] = new JsonObject
                                {
                                    ["surfaceId"] = "surf-target",
                                    ["catalogId"] = catalog.CatalogId,
                                    ["components"] = new JsonArray
                                    {
                                        new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "Initial" },
                                    },
                                },
                            },
                        },
                    },
                },
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Refresh" },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["copilotkit"] = new JsonObject
                {
                    ["ui"] = new JsonObject
                    {
                        ["action"] = new JsonObject { ["surfaceId"] = "surf-target" },
                    },
                },
            },
        };

        var resp2 = await client.PostAsync(
            "/api/copilotkit/agent/default/run",
            new StringContent(turn2.ToJsonString(), Encoding.UTF8, "application/json"));
        var events2 = await ParseSseEventsAsync(resp2);

        events2.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").Should().BeFalse();
        var deltas = events2.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA").ToList();
        deltas.Should().NotBeEmpty();
        deltas.All(d => d["messageId"]?.GetValue<string>() == "genui:surf-target").Should().BeTrue();
    }

    [Fact]
    public async Task CopilotKitHost_RuntimeEndpoints_InfoConnectAndStopCancelInFlightRun()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async IAsyncEnumerable<ChatResponseUpdate> SlowStream(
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

        var fake = new FakeStreamingChatClient();
        fake.EnqueueHandler(SlowStream);

        var (app, client, _) = await CreateCopilotKitHostAsync(fake);
        await using var _ = app;
        using var __ = client;

        // GET /api/copilotkit/info
        var infoResp = await client.GetAsync("/api/copilotkit/info");
        infoResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var infoJson = JsonNode.Parse(await infoResp.Content.ReadAsStringAsync())!.AsObject();
        infoJson["agents"]?["default"]?["name"]?.GetValue<string>().Should().Be("default");
        infoJson["a2uiEnabled"]!.GetValue<bool>().Should().BeTrue();
        infoJson["a2ui"]?["enabled"]?.GetValue<bool>().Should().BeTrue();
        infoJson["openGenerativeUIEnabled"]!.GetValue<bool>().Should().BeFalse();

        // POST /api/copilotkit/agent/default/connect
        var connectResp = await client.PostAsync(
            "/api/copilotkit/agent/default/connect",
            new StringContent("""{"threadId":"t1"}""", Encoding.UTF8, "application/json"));
        connectResp.StatusCode.Should().Be(HttpStatusCode.OK);
        connectResp.Content.Headers.ContentType?.MediaType.Should().Be("text/event-stream");

        // Start a hanging run and cancel it via /stop/{threadId}
        var runInput = new JsonObject
        {
            ["threadId"] = "t-ck-stop",
            ["runId"] = "r-ck-stop",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Slow" },
            },
        };

        var runTask = client.PostAsync(
            "/api/copilotkit/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var stopResp = await client.PostAsync(
            "/api/copilotkit/agent/default/stop/t-ck-stop",
            new StringContent("""{"runId":"r-ck-stop"}""", Encoding.UTF8, "application/json"));
        stopResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var stopBody = JsonNode.Parse(await stopResp.Content.ReadAsStringAsync())!.AsObject();
        stopBody["stopped"]!.GetValue<bool>().Should().BeTrue();
        stopBody["interrupt"]?["code"]?.GetValue<string>().Should().Be("STOPPED");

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
    public async Task CopilotKitHost_StopEndpoint_EnforcesMaxBodyBytesAndAllowsEmptyAndValidBodies()
    {
        var fake = new FakeStreamingChatClient();
        var (app, client, _) = await CreateCopilotKitHostAsync(fake);
        await using var _ = app;
        using var __ = client;

        // Empty body -> 200 OK
        var emptyResp = await client.PostAsync(
            "/api/copilotkit/agent/default/stop/t-idle",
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
            "/api/copilotkit/agent/default/stop/t-idle",
            new StringContent(exactBody, Encoding.UTF8, "application/json"));
        exactResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Oversized with Content-Length (16 KiB + 1 byte) -> 413 Payload Too Large
        var overBody = prefix + new string('a', maxBytes + 1 - prefix.Length - suffix.Length) + suffix;
        Encoding.UTF8.GetByteCount(overBody).Should().Be(maxBytes + 1);

        var overLengthResp = await client.PostAsync(
            "/api/copilotkit/agent/default/stop/t-idle",
            new StringContent(overBody, Encoding.UTF8, "application/json"));
        overLengthResp.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);

        // Oversized without Content-Length (streamed bytes exceed limit) -> 413 Payload Too Large
        var overStreamResp = await client.PostAsync(
            "/api/copilotkit/agent/default/stop/t-idle",
            new UnboundedLengthJsonContent(overBody));
        overStreamResp.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task CopilotKitHost_InfoEndpoint_AdvertisesOpenGenerativeUiAndA2uiCapabilities()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddA2uiCopilotKitHosting();

        var app = builder.Build();
        app.MapCopilotKitRuntimeEndpoints(rt =>
        {
            rt.IntelligentUiEnabled = true;
            rt.A2uiEnabled = true;
            rt.A2uiAgentIds = ["default", "analytics"];
            rt.McpAppsEnabled = true;
            rt.McpAppsBridgeRoutePrefix = "/api/mcp-apps";
        });
        await app.StartAsync();

        await using var _ = app;
        using var client = app.GetTestClient();

        var infoResp = await client.GetAsync("/api/copilotkit/info");
        infoResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var infoJson = JsonNode.Parse(await infoResp.Content.ReadAsStringAsync())!.AsObject();
        infoJson["openGenerativeUIEnabled"]!.GetValue<bool>().Should().BeTrue();
        infoJson["a2uiEnabled"]!.GetValue<bool>().Should().BeTrue();
        infoJson["a2ui"]!["enabled"]!.GetValue<bool>().Should().BeTrue();
        infoJson["a2ui"]!["agents"]!.AsArray().Select(n => n!.GetValue<string>())
            .Should().Equal("default", "analytics");
        infoJson["mcpAppsEnabled"]!.GetValue<bool>().Should().BeTrue();
        infoJson["mcpApps"]!["enabled"]!.GetValue<bool>().Should().BeTrue();
        infoJson["mcpApps"]!["bridgeBaseUrl"]!.GetValue<string>().Should().Be("/api/mcp-apps");
    }
}
