using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.BasicCatalog;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Processor;
using A2UI.AgentSdk.Schema;
using A2UI.Extensions.AI;
using FluentAssertions;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace A2UI.Hosting.AGUI.Tests;

public sealed class A2uiHostingIntegrationTests
{
    private sealed class FakeStreamingChatClient : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _handlers = new();

        public List<IReadOnlyList<ChatMessage>> RecordedCalls { get; } = [];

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
            RecordedCalls.Add(list);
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

    private sealed class RecordingRunObserver : IA2uiAguiRunObserver
    {
        public IEnumerable<AgentResponseUpdate> OnRunStarting(A2uiAguiRunContext context) =>
            [A2uiSurfaceEmitter.CustomEvent("app.telemetry", new JsonObject { ["event"] = "start", ["surfaceId"] = context.SurfaceId })];

        public IEnumerable<AgentResponseUpdate> OnSurfacePainted(
            A2uiAguiRunContext context,
            int componentCount,
            bool progressive,
            bool isUpdate) =>
            [A2uiSurfaceEmitter.CustomEvent("app.telemetry", new JsonObject { ["event"] = "paint", ["count"] = componentCount, ["progressive"] = progressive })];

        public IEnumerable<AgentResponseUpdate> OnRunCompleted(
            A2uiAguiRunContext context,
            A2uiChatResult result,
            IReadOnlyList<JsonObject> finalComponents,
            JsonObject finalData) =>
            [A2uiSurfaceEmitter.CustomEvent("app.telemetry", new JsonObject { ["event"] = "complete", ["format"] = result.Format.ToWireName() })];
    }

    private static async Task<(WebApplication App, HttpClient Client, A2uiCatalog Catalog, ActiveRunRegistry Registry)> CreateTestHostAsync(
        FakeStreamingChatClient fakeChatClient,
        Action<A2uiAguiAgentOptions>? configureAgent = null,
        Action<A2uiExpressEndpointOptions>? configureExpress = null)
    {
        var catalog = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var config = new CatalogConfig(catalog);
        var generator = new A2uiGenerator([config]);
        var decompilerService = new A2uiExpressDecompilerService(catalog);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddA2uiAguiHosting();
        builder.Services.AddSingleton(decompilerService);

        builder.Services.AddSingleton<IChatClient>(_ => fakeChatClient
            .AsBuilder()
            .UseA2ui(generator, opts =>
            {
                opts.MaxCompileRetries = 1;
                opts.EnableExpressToDirectJsonFallback = true;
            })
            .Build());

        builder.Services.AddSingleton(sp =>
        {
            var agentOptions = new A2uiAguiAgentOptions
            {
                Name = "default",
                Description = "Generic AG-UI A2UI Agent",
                Catalog = catalog,
            };
            configureAgent?.Invoke(agentOptions);
            return new A2uiAguiAgent(
                sp.GetRequiredService<IChatClient>(),
                agentOptions,
                sp.GetRequiredService<ActiveRunRegistry>(),
                sp.GetRequiredService<ILoggerFactory>());
        });

        var app = builder.Build();
        app.UseAguiActivityMessageCompatibility("/agui/run");
        app.MapAGUIServer(
            "/agui/run",
            (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());
        app.MapA2uiExpressEndpoint("/api/express", configureExpress);

        await app.StartAsync();
        return (app, app.GetTestClient(), catalog, app.Services.GetRequiredService<ActiveRunRegistry>());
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
    public async Task GenericAguiHost_DefaultOptions_StreamsA2uiSurfaceWithoutPlaygroundEvents()
    {
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("""
            <a2ui>
            root = Column([title, subtitle])
            title = Text("Hello AG-UI")
            subtitle = Text("Pure standard surface")
            </a2ui>
            """, chunkSize: 16);

        var (app, client, catalog, _) = await CreateTestHostAsync(fake);
        await using var _ = app;
        using var __ = client;

        var runInput = new JsonObject
        {
            ["threadId"] = "t-generic",
            ["runId"] = "r-generic",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build a card" },
            },
        };

        var resp = await client.PostAsync(
            "/agui/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);

        // No custom events emitted unless caller configures a RunObserverFactory
        events.Any(e => e["type"]?.GetValue<string>() == "CUSTOM").Should().BeFalse();

        var snapshot = events.Single(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT");
        snapshot["activityType"]!.GetValue<string>().Should().Be(A2uiSurfaceEnvelopeOptions.DefaultActivityType);
        snapshot["messageId"]!.GetValue<string>().Should().StartWith("a2ui:");
        snapshot["content"]!["catalogId"]!.GetValue<string>().Should().Be(catalog.CatalogId);

        var allComponents = events
            .Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA")
            .SelectMany(e => e["patch"]!.AsArray().OfType<JsonObject>())
            .Where(p => p["path"]?.GetValue<string>() == "/operations/-")
            .Select(p => p["value"] as JsonObject)
            .Where(op => op?["updateComponents"] is JsonObject)
            .SelectMany(op => op!["updateComponents"]!["components"]!.AsArray().OfType<JsonObject>())
            .ToList();

        allComponents.Any(c => c["id"]?.GetValue<string>() == "title" && c["component"]?.GetValue<string>() == "Text").Should().BeTrue();
        allComponents.Any(c => c["id"]?.GetValue<string>() == "subtitle" && c["component"]?.GetValue<string>() == "Text").Should().BeTrue();
        allComponents.Any(c => c["component"]?.GetValue<string>() == "Blueprint").Should().BeFalse();
    }

    [Fact]
    public async Task GenericAguiHost_WithObserverAndPlaceholderFactory_EmitsCustomEventsAndPlaceholders()
    {
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("""
            <a2ui>
            root = Column([title, subtitle])
            title = Text("Progressive Title")
            subtitle = Text("Progressive Subtitle")
            </a2ui>
            """, chunkSize: 16);

        var (app, client, _, _) = await CreateTestHostAsync(
            fake,
            configureAgent: opts =>
            {
                opts.PendingChildPlaceholderFactory = id => new JsonObject
                {
                    ["id"] = id,
                    ["component"] = "LoadingPlaceholder",
                };
                opts.RunObserverFactory = () => new RecordingRunObserver();
            });
        await using var _ = app;
        using var __ = client;

        var runInput = new JsonObject
        {
            ["threadId"] = "t-obs",
            ["runId"] = "r-obs",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build progressive UI" },
            },
        };

        var resp = await client.PostAsync(
            "/agui/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);

        var customEvents = events.Where(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["name"]?.GetValue<string>() == "app.telemetry").ToList();
        customEvents.Select(e => e["value"]?["event"]?.GetValue<string>())
            .Should().Contain(["start", "paint", "complete"]);

        var allUpsertedComponents = events
            .Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA")
            .SelectMany(e => e["patch"]!.AsArray().OfType<JsonObject>())
            .Where(p => p["path"]?.GetValue<string>() == "/operations/-")
            .Select(p => p["value"] as JsonObject)
            .Where(op => op?["updateComponents"] is JsonObject)
            .SelectMany(op => op!["updateComponents"]!["components"]!.AsArray().OfType<JsonObject>())
            .ToList();

        allUpsertedComponents.Any(c => c["component"]?.GetValue<string>() == "LoadingPlaceholder").Should().BeTrue();
        allUpsertedComponents.Any(c => c["id"]?.GetValue<string>() == "title" && c["component"]?.GetValue<string>() == "Text").Should().BeTrue();
    }

    [Fact]
    public async Task GenericAguiHost_ExpressFailsTwice_FallsBackToDirectJson()
    {
        var fake = new FakeStreamingChatClient();
        var (app, client, catalog, _) = await CreateTestHostAsync(
            fake,
            configureAgent: opts => opts.RunObserverFactory = () => new RecordingRunObserver());
        await using var _ = app;
        using var __ = client;

        fake.EnqueueTextReply("<a2ui>\nroot = InvalidA()\n</a2ui>");
        fake.EnqueueTextReply("<a2ui>\nroot = InvalidB()\n</a2ui>");
        fake.EnqueueTextReply($$"""
            <a2ui-json>
            [
              { "version": "1.0", "createSurface": { "surfaceId": "fb", "catalogId": "{{catalog.CatalogId}}" } },
              { "version": "1.0", "updateComponents": { "surfaceId": "fb", "components": [{ "id": "root", "component": "Text", "text": "Fallback" }] } }
            ]
            </a2ui-json>
            """);

        var runInput = new JsonObject
        {
            ["threadId"] = "t-fb",
            ["runId"] = "r-fb",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build fallback" },
            },
        };

        var resp = await client.PostAsync(
            "/agui/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(resp);

        fake.RecordedCalls.Should().HaveCount(3);
        var complete = events.Last(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["value"]?["event"]?.GetValue<string>() == "complete");
        complete["value"]?["format"]?.GetValue<string>().Should().Be("json");
    }

    [Fact]
    public async Task GenericAguiHost_ExpressEndpoint_EnforcesLimitsAndDecompiles()
    {
        var fake = new FakeStreamingChatClient();
        var (app, client, catalog, _) = await CreateTestHostAsync(fake, configureExpress: opts => opts.MaxComponents = 2);
        await using var _ = app;
        using var __ = client;

        var validPayload = new JsonObject
        {
            ["ops"] = new JsonArray
            {
                new JsonObject
                {
                    ["version"] = "1.0",
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "s1",
                        ["catalogId"] = catalog.CatalogId,
                        ["components"] = new JsonArray
                        {
                            new JsonObject { ["id"] = "root", ["component"] = "Column", ["children"] = new JsonArray("my-text") },
                            new JsonObject { ["id"] = "my-text", ["component"] = "Text", ["text"] = "Hi" },
                        },
                    },
                },
            },
        };

        var okResp = await client.PostAsync(
            "/api/express",
            new StringContent(validPayload.ToJsonString(), Encoding.UTF8, "application/json"));
        okResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var okBody = JsonNode.Parse(await okResp.Content.ReadAsStringAsync())!.AsObject();
        okBody["renamed"]!.GetValue<int>().Should().Be(1);
        okBody["express"]!.GetValue<string>().Should().Contain("my_text = Text(\"Hi\")");

        // Exceeding MaxComponents (3 > 2) returns 413
        var tooManyPayload = new JsonObject
        {
            ["ops"] = new JsonArray
            {
                new JsonObject
                {
                    ["version"] = "1.0",
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "s1",
                        ["catalogId"] = catalog.CatalogId,
                        ["components"] = new JsonArray
                        {
                            new JsonObject { ["id"] = "root", ["component"] = "Column", ["children"] = new JsonArray("a", "b") },
                            new JsonObject { ["id"] = "a", ["component"] = "Text", ["text"] = "A" },
                            new JsonObject { ["id"] = "b", ["component"] = "Text", ["text"] = "B" },
                        },
                    },
                },
            },
        };

        var tooLargeResp = await client.PostAsync(
            "/api/express",
            new StringContent(tooManyPayload.ToJsonString(), Encoding.UTF8, "application/json"));
        tooLargeResp.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);

        // Unknown catalog -> 422
        var invalidCatalogPayload = new JsonObject
        {
            ["ops"] = new JsonArray
            {
                new JsonObject
                {
                    ["version"] = "1.0",
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "s1",
                        ["catalogId"] = "https://unknown.invalid/catalog",
                        ["components"] = new JsonArray
                        {
                            new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "Hi" },
                        },
                    },
                },
            },
        };

        var unprocessableResp = await client.PostAsync(
            "/api/express",
            new StringContent(invalidCatalogPayload.ToJsonString(), Encoding.UTF8, "application/json"));
        unprocessableResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task GenericAguiHost_ActiveRunRegistry_CancelsInFlightRun()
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

        var (app, client, _, registry) = await CreateTestHostAsync(fake);
        await using var _ = app;
        using var __ = client;

        var runInput = new JsonObject
        {
            ["threadId"] = "t-cancel",
            ["runId"] = "r-cancel",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Slow" },
            },
        };

        var runTask = client.PostAsync(
            "/agui/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        registry.TryStop("t-cancel", "r-cancel").Should().BeTrue();

        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var runResp = await runTask.WaitAsync(TimeSpan.FromSeconds(5));
        runResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
