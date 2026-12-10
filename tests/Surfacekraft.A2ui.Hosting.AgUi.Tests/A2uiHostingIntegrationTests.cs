using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using AwesomeAssertions;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.Hosting.AgUi.Tests;

public sealed class A2uiHostingIntegrationTests
{
    private sealed class FakeStreamingChatClient : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _handlers = new();

        public List<IReadOnlyList<ChatMessage>> RecordedCalls { get; } = [];
        public List<ChatOptions?> RecordedOptions { get; } = [];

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
            RecordedOptions.Add(options);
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

    private sealed class ToolRecordingRunObserver : IA2uiAguiRunObserver
    {
        public bool EmitPreCompositionSurface { get; init; }

        public IEnumerable<AgentResponseUpdate> OnToolCall(A2uiAguiRunContext context, FunctionCallContent call)
        {
            yield return A2uiSurfaceEmitter.CustomEvent(
                "app.tool",
                new JsonObject
                {
                    ["event"] = "start",
                    ["tool"] = call.Name,
                    ["callId"] = call.CallId,
                });

            if (EmitPreCompositionSurface)
            {
                yield return A2uiSurfaceEmitter.CreateSurface(
                    context.SurfaceId,
                    context.CatalogId,
                    components:
                    [
                        new JsonObject
                        {
                            ["id"] = "root",
                            ["component"] = "Text",
                            ["text"] = $"Running {call.Name}...",
                        },
                    ]);
            }
        }

        public IEnumerable<AgentResponseUpdate> OnToolResult(A2uiAguiRunContext context, FunctionResultContent result) =>
        [
            A2uiSurfaceEmitter.CustomEvent(
                "app.tool",
                new JsonObject
                {
                    ["event"] = "done",
                    ["callId"] = result.CallId,
                }),
        ];
    }

    [Fact]
    public async Task GenericAguiHost_CatalogResolverAndCapabilitiesResolver_NegotiatesPerRunCatalog()
    {
        var basic = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var altSchema = (JsonObject)basic.CatalogSchema.DeepClone();
        const string altCatalogId = "https://example.invalid/a2ui/alt/v1";
        altSchema["catalogId"] = altCatalogId;
        altSchema["instructions"] = "ALT_CATALOG_UNIQUE_INSTRUCTIONS: prefer concise Text blocks.";
        var altCatalog = new A2uiCatalog(
            A2uiVersion.V10,
            altCatalogId,
            basic.ServerToClientSchema,
            basic.CommonTypesSchema,
            altSchema);

        var generator = new A2uiGenerator([new CatalogConfig(basic), new CatalogConfig(altCatalog)]);
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("""
            <a2ui>
            root = Text("Alt catalog reply")
            </a2ui>
            """, chunkSize: 32);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddA2uiAguiHosting();
        builder.Services.AddSingleton<IChatClient>(_ => fake
            .AsBuilder()
            .UseA2ui(generator)
            .Build());

        builder.Services.AddSingleton(sp =>
        {
            static string? GetRequestedCatalog(global::AGUI.Abstractions.RunAgentInput? input) =>
                input?.ForwardedProperties is System.Text.Json.JsonElement fp &&
                fp.ValueKind == System.Text.Json.JsonValueKind.Object &&
                fp.TryGetProperty("catalogId", out var prop)
                    ? prop.GetString()
                    : null;

            var agentOptions = new A2uiAguiAgentOptions
            {
                Catalog = basic,
                CatalogResolver = input =>
                    string.Equals(GetRequestedCatalog(input), altCatalogId, StringComparison.Ordinal)
                        ? altCatalog
                        : basic,
                RendererCapabilitiesResolver = input =>
                {
                    var effectiveId = string.Equals(GetRequestedCatalog(input), altCatalogId, StringComparison.Ordinal)
                        ? altCatalogId
                        : basic.CatalogId;
                    return new JsonObject
                    {
                        [A2uiSurfaceEmitter.A2uiVersion] = new JsonObject
                        {
                            ["supportedCatalogIds"] = new JsonArray(effectiveId),
                        },
                    };
                },
            };

            return new A2uiAguiAgent(
                sp.GetRequiredService<IChatClient>(),
                agentOptions,
                sp.GetRequiredService<ActiveRunRegistry>(),
                sp.GetRequiredService<ILoggerFactory>());
        });

        var app = builder.Build();
        app.UseAguiActivityMessageCompatibility("/agui/run");
        app.MapAGUIServer("/agui/run", (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());
        await app.StartAsync();
        await using var _ = app;
        using var client = app.GetTestClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "t-cat",
            ["runId"] = "r-cat",
            ["forwardedProps"] = new JsonObject { ["catalogId"] = altCatalogId },
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Use alt catalog" },
            },
        };

        var resp = await client.PostAsync(
            "/agui/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));

        var events = await ParseSseEventsAsync(resp);
        var snapshot = events.Single(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT");
        snapshot["content"]!["catalogId"]!.GetValue<string>().Should().Be(altCatalogId);
        fake.RecordedCalls.Should().ContainSingle();
        fake.RecordedCalls[0].First(m => m.Role == ChatRole.System).Text
            .Should().Contain("ALT_CATALOG_UNIQUE_INSTRUCTIONS");
    }

    [Fact]
    public async Task GenericAguiHost_ConfigureChatOptionsWithFunctionInvocation_ForwardsToolsAndEmitsToolEvents()
    {
        var catalog = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var generator = new A2uiGenerator([new CatalogConfig(catalog)]);
        var fake = new FakeStreamingChatClient();

        var toolInvoked = false;
        var sampleTool = AIFunctionFactory.Create(
            (string project) =>
            {
                toolInvoked = true;
                return $"Health OK for {project}";
            },
            name: "get_sample_health",
            description: "Gets sample project health.");

        // Turn 1: model requests tool call
        fake.EnqueueHandler((_, ct) => StreamSingleUpdate(
            new ChatResponseUpdate
            {
                Role = ChatRole.Assistant,
                Contents =
                [
                    new FunctionCallContent(
                        callId: "call-1",
                        name: "get_sample_health",
                        arguments: new Dictionary<string, object?> { ["project"] = "Surfacekraft.A2ui.Core" }),
                ],
            },
            ct));

        // Turn 2 (inside FunctionInvokingChatClient loop): model emits A2UI using tool result
        fake.EnqueueTextReply("""
            <a2ui>
            root = Text("Health OK for Surfacekraft.A2ui.Core")
            </a2ui>
            """, chunkSize: 32);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddA2uiAguiHosting();
        builder.Services.AddSingleton<IChatClient>(_ => fake
            .AsBuilder()
            .UseFunctionInvocation()
            .UseA2ui(generator)
            .Build());

        builder.Services.AddSingleton(sp =>
        {
            var agentOptions = new A2uiAguiAgentOptions
            {
                Catalog = catalog,
                ConfigureChatOptions = (_, opts) =>
                {
                    opts.Tools = [sampleTool];
                },
                RunObserverFactory = () => new ToolRecordingRunObserver
                {
                    EmitPreCompositionSurface = true,
                },
            };
            return new A2uiAguiAgent(
                sp.GetRequiredService<IChatClient>(),
                agentOptions,
                sp.GetRequiredService<ActiveRunRegistry>(),
                sp.GetRequiredService<ILoggerFactory>());
        });

        var app = builder.Build();
        app.UseAguiActivityMessageCompatibility("/agui/run");
        app.MapAGUIServer("/agui/run", (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());
        await app.StartAsync();
        await using var _ = app;
        using var client = app.GetTestClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "t-tools",
            ["runId"] = "r-tools",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Check sample health" },
            },
        };

        var resp = await client.PostAsync(
            "/agui/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(resp);

        toolInvoked.Should().BeTrue();
        fake.RecordedOptions.Should().HaveCount(2);
        fake.RecordedOptions[0]?.Tools.Should().ContainSingle(t => t.Name == "get_sample_health");

        var toolEvents = events.Where(e =>
            e["type"]?.GetValue<string>() == "CUSTOM" &&
            e["name"]?.GetValue<string>() == "app.tool").ToList();
        toolEvents.Select(e => e["value"]?["event"]?.GetValue<string>())
            .Should().Equal("start", "done");
        toolEvents[0]["value"]!["tool"]!.GetValue<string>().Should().Be("get_sample_health");
        toolEvents[0]["value"]!["callId"]!.GetValue<string>().Should().Be("call-1");
        toolEvents[1]["value"]!["callId"]!.GetValue<string>().Should().Be("call-1");

        // Pre-composition surface and final surface both share the same surface messageId and use replace=true.
        var snapshots = events.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").ToList();
        snapshots.Should().HaveCount(2);
        snapshots[0]["messageId"]!.GetValue<string>().Should().Be(snapshots[1]["messageId"]!.GetValue<string>());
    }

    [Fact]
    public async Task GenericAguiHost_CustomOperationsPropertyName_EmitsAndReplaysConfiguredProperty()
    {
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("""
            <a2ui>
            root = Text("First")
            </a2ui>
            """, chunkSize: 32);
        fake.EnqueueTextReply("""
            <a2ui>
            root = Text("Updated")
            </a2ui>
            """, chunkSize: 32);

        var (app, client, catalog, _) = await CreateTestHostAsync(
            fake,
            configureAgent: opts => opts.Envelope.OperationsPropertyName = "a2ui_operations");
        await using var _ = app;
        using var __ = client;

        // Turn 1: emits snapshot with a2ui_operations and delta patching /a2ui_operations/-
        var turn1 = new JsonObject
        {
            ["threadId"] = "t-ops-prop",
            ["runId"] = "r-ops-prop-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build card" },
            },
        };

        var resp1 = await client.PostAsync(
            "/agui/run",
            new StringContent(turn1.ToJsonString(), Encoding.UTF8, "application/json"));
        var events1 = await ParseSseEventsAsync(resp1);

        var snapshot1 = events1.Single(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT");
        snapshot1["content"]!["operations"].Should().BeNull();
        snapshot1["content"]!["a2ui_operations"]!.AsArray().Should().ContainSingle();

        var deltas1 = events1.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA").ToList();
        deltas1.SelectMany(d => d["patch"]!.AsArray().OfType<JsonObject>())
            .Any(p => p["path"]?.GetValue<string>() == "/a2ui_operations/-")
            .Should().BeTrue();
        deltas1.SelectMany(d => d["patch"]!.AsArray().OfType<JsonObject>())
            .Any(p => p["path"]?.GetValue<string>() == "/operations/-")
            .Should().BeFalse();

        // Turn 2: replays activity message carrying a2ui_operations for in-place follow-up
        var surfaceId = snapshot1["content"]!["surfaceId"]!.GetValue<string>();
        var messageId = snapshot1["messageId"]!.GetValue<string>();
        var turn2 = new JsonObject
        {
            ["threadId"] = "t-ops-prop",
            ["runId"] = "r-ops-prop-2",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build card" },
                new JsonObject
                {
                    ["id"] = messageId,
                    ["role"] = "activity",
                    ["activityType"] = A2uiSurfaceEnvelopeOptions.DefaultActivityType,
                    ["content"] = new JsonObject
                    {
                        ["surfaceId"] = surfaceId,
                        ["catalogId"] = catalog.CatalogId,
                        ["status"] = "ready",
                        ["a2ui_operations"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["version"] = "1.0",
                                ["createSurface"] = new JsonObject
                                {
                                    ["surfaceId"] = surfaceId,
                                    ["catalogId"] = catalog.CatalogId,
                                    ["components"] = new JsonArray
                                    {
                                        new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "First" },
                                    },
                                },
                            },
                        },
                    },
                },
                new JsonObject { ["id"] = "m2", ["role"] = "user", ["content"] = "Update it" },
            },
        };

        var resp2 = await client.PostAsync(
            "/agui/run",
            new StringContent(turn2.ToJsonString(), Encoding.UTF8, "application/json"));
        var events2 = await ParseSseEventsAsync(resp2);

        events2.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").Should().BeFalse();
        var deltas2 = events2.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA").ToList();
        deltas2.Should().NotBeEmpty();
        deltas2.All(d => d["messageId"]?.GetValue<string>() == messageId).Should().BeTrue();
        deltas2.SelectMany(d => d["patch"]!.AsArray().OfType<JsonObject>())
            .Any(p => p["path"]?.GetValue<string>() == "/a2ui_operations/-")
            .Should().BeTrue();

        var turn2UserPrompt = fake.RecordedCalls[1].Last(m => m.Role == ChatRole.User).Text;
        turn2UserPrompt.Should().Contain(surfaceId);
    }

    private sealed class ReasoningRecordingRunObserver : IA2uiAguiRunObserver
    {
        public List<(string? Text, string? ProtectedData)> Observed { get; } = [];

        public IEnumerable<AgentResponseUpdate> OnReasoning(A2uiAguiRunContext context, TextReasoningContent reasoning)
        {
            Observed.Add((reasoning.Text, reasoning.ProtectedData));
            yield return A2uiSurfaceEmitter.CustomEvent(
                "app.reasoning",
                new JsonObject
                {
                    ["surfaceId"] = context.SurfaceId,
                    ["text"] = reasoning.Text,
                });
        }
    }

    [Fact]
    public async Task GenericAguiHost_TextReasoningContent_StreamsReasoningLifecycleBeforeSurfaceAndInvokesObserver()
    {
        var fake = new FakeStreamingChatClient();
        fake.EnqueueHandler((_, ct) => StreamUpdates(
            [
                new ChatResponseUpdate(ChatRole.Assistant, [new TextReasoningContent("Planning layout...")]),
                new ChatResponseUpdate(ChatRole.Assistant, [new TextReasoningContent(" Choosing Column.") { ProtectedData = "enc-sig-1" }]),
                new ChatResponseUpdate(ChatRole.Assistant, "<a2ui>\nroot = Column([title])\ntitle = Text(\"Reasoned UI\")\n</a2ui>"),
            ],
            ct));

        var observer = new ReasoningRecordingRunObserver();
        var (app, client, _, _) = await CreateTestHostAsync(
            fake,
            configureAgent: opts => opts.RunObserverFactory = () => observer);
        await using var _ = app;
        using var __ = client;

        var runInput = new JsonObject
        {
            ["threadId"] = "t-reason",
            ["runId"] = "r-reason",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build card with thinking" },
            },
        };

        var resp = await client.PostAsync(
            "/agui/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(resp);

        observer.Observed.Should().HaveCount(2);
        observer.Observed[0].Text.Should().Be("Planning layout...");
        observer.Observed[1].ProtectedData.Should().Be("enc-sig-1");

        var reasoningEvents = events
            .Select((ev, index) => (Event: ev, Index: index, Type: ev["type"]?.GetValue<string>()))
            .Where(x => x.Type is not null && x.Type.StartsWith("REASONING_", StringComparison.Ordinal))
            .ToList();

        reasoningEvents.Select(x => x.Type).Should().Equal(
            "REASONING_START",
            "REASONING_MESSAGE_START",
            "REASONING_MESSAGE_CONTENT",
            "REASONING_MESSAGE_CONTENT",
            "REASONING_ENCRYPTED_VALUE",
            "REASONING_MESSAGE_END",
            "REASONING_END");

        var messageId = reasoningEvents[0].Event["messageId"]!.GetValue<string>();
        messageId.Should().StartWith("reason-");
        reasoningEvents[1].Event["messageId"]!.GetValue<string>().Should().Be(messageId);
        reasoningEvents[1].Event["role"]!.GetValue<string>().Should().Be("reasoning");
        reasoningEvents[2].Event["delta"]!.GetValue<string>().Should().Be("Planning layout...");
        reasoningEvents[3].Event["delta"]!.GetValue<string>().Should().Be(" Choosing Column.");
        reasoningEvents[4].Event["subtype"]!.GetValue<string>().Should().Be("message");
        reasoningEvents[4].Event["entityId"]!.GetValue<string>().Should().Be(messageId);
        reasoningEvents[4].Event["encryptedValue"]!.GetValue<string>().Should().Be("enc-sig-1");
        reasoningEvents[5].Event["messageId"]!.GetValue<string>().Should().Be(messageId);
        reasoningEvents[6].Event["messageId"]!.GetValue<string>().Should().Be(messageId);

        var snapshotIndex = events.FindIndex(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT");
        snapshotIndex.Should().BeGreaterThan(reasoningEvents.Last().Index);
    }

    [Fact]
    public async Task GenericAguiHost_EmitReasoningUpdatesFalse_SuppressesAguiReasoningEvents()
    {
        var fake = new FakeStreamingChatClient();
        fake.EnqueueHandler((_, ct) => StreamUpdates(
            [
                new ChatResponseUpdate(ChatRole.Assistant, [new TextReasoningContent("Hidden thinking")]),
                new ChatResponseUpdate(ChatRole.Assistant, "<a2ui>\nroot = Text(\"Done\")\n</a2ui>"),
            ],
            ct));

        var observer = new ReasoningRecordingRunObserver();
        var (app, client, _, _) = await CreateTestHostAsync(
            fake,
            configureAgent: opts =>
            {
                opts.EmitReasoningUpdates = false;
                opts.RunObserverFactory = () => observer;
            });
        await using var _ = app;
        using var __ = client;

        var runInput = new JsonObject
        {
            ["threadId"] = "t-reason-off",
            ["runId"] = "r-reason-off",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Build card" },
            },
        };

        var resp = await client.PostAsync(
            "/agui/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(resp);

        events.Any(e => e["type"]?.GetValue<string>()?.StartsWith("REASONING_", StringComparison.Ordinal) == true)
            .Should().BeFalse();
        observer.Observed.Should().ContainSingle();
        events.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").Should().BeTrue();
    }

    [Fact]
    public async Task GenericAguiHost_MultiTurnWithReplayedReasoningAndActivityMessages_Succeeds()
    {
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("""
            <a2ui>
            root = Text("Updated after reasoning replay")
            </a2ui>
            """, chunkSize: 32);

        var (app, client, catalog, _) = await CreateTestHostAsync(fake);
        await using var _ = app;
        using var __ = client;

        var turn2 = new JsonObject
        {
            ["threadId"] = "t-reason-replay",
            ["runId"] = "r-reason-replay",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Build card" },
                new JsonObject { ["id"] = "reason-1", ["role"] = "reasoning", ["content"] = "Turn 1 thoughts" },
                new JsonObject
                {
                    ["id"] = "a2ui:surf-1",
                    ["role"] = "activity",
                    ["activityType"] = A2uiSurfaceEnvelopeOptions.DefaultActivityType,
                    ["content"] = new JsonObject
                    {
                        ["surfaceId"] = "surf-1",
                        ["catalogId"] = catalog.CatalogId,
                        ["status"] = "ready",
                        ["operations"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["version"] = "1.0",
                                ["createSurface"] = new JsonObject
                                {
                                    ["surfaceId"] = "surf-1",
                                    ["catalogId"] = catalog.CatalogId,
                                    ["components"] = new JsonArray
                                    {
                                        new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "Turn 1" },
                                    },
                                },
                            },
                        },
                    },
                },
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Update it" },
            },
        };

        var resp = await client.PostAsync(
            "/agui/run",
            new StringContent(turn2.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(resp);

        events.Any(e => e["type"]?.GetValue<string>() == "RUN_ERROR").Should().BeFalse();
        events.Any(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA").Should().BeTrue();
        fake.RecordedCalls.Should().ContainSingle();
        fake.RecordedCalls[0].Last(m => m.Role == ChatRole.User).Text.Should().Contain("surf-1");
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> StreamSingleUpdate(
        ChatResponseUpdate update,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        yield return update;
        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> StreamUpdates(
        IReadOnlyList<ChatResponseUpdate> updates,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        foreach (var update in updates)
        {
            ct.ThrowIfCancellationRequested();
            yield return update;
            await Task.Yield();
        }
    }
}
