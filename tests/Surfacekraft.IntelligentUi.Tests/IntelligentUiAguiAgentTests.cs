using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.IntelligentUi.Hosting.AgUi;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class IntelligentUiAguiAgentTests
{
    private sealed class ScriptedChatClient : IChatClient
    {
        private readonly Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> _handler;

        public ScriptedChatClient(
            Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> handler) =>
            _handler = handler;

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            _handler(messages.ToList(), options, cancellationToken);

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private sealed class RecordingRouter(Func<PresentationRoutingContext, PresentationDecision> decide) : IPresentationRouter
    {
        public int CallCount { get; private set; }

        public Task<PresentationDecision> RouteAsync(
            PresentationRoutingContext context,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(decide(context));
        }
    }

    private static async Task<(WebApplication App, HttpClient Client)> CreateHybridHostAsync(
        IPresentationRouter router)
    {
        var catalog = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var generator = new A2uiGenerator([new CatalogConfig(catalog)]);

        var a2uiClient = new ScriptedChatClient((_, _, ct) => StreamA2ui(ct));
        var widgetClient = new ScriptedChatClient((_, _, ct) => StreamIntelligentUi(ct));
        var textClient = new ScriptedChatClient((_, _, ct) => StreamText(ct));

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddIntelligentUiHosting();
        builder.Services.AddSingleton(sp =>
        {
            var registry = sp.GetRequiredService<ActiveRunRegistry>();
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();

            var a2uiAgent = new A2uiAguiAgent(
                a2uiClient.AsBuilder().UseA2ui(generator).Build(),
                new A2uiAguiAgentOptions { Catalog = catalog },
                registry,
                loggerFactory);

            var widgetAgent = new IntelligentUiWidgetAguiAgent(
                widgetClient,
                new IntelligentUiWidgetAguiAgentOptions { EmitToolCallEvents = false },
                registry,
                loggerFactory);

            return new IntelligentUiAguiAgent(
                a2uiAgent,
                widgetAgent,
                textClient,
                router,
                new IntelligentUiAguiAgentOptions(),
                registry,
                loggerFactory);
        });

        var app = builder.Build();
        app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");
        app.MapAGUIServer(
            "/api/agui/agent/default/run",
            (HttpContext ctx) => ctx.RequestServices.GetRequiredService<IntelligentUiAguiAgent>());

        await app.StartAsync();
        return (app, app.GetTestClient());

        static async IAsyncEnumerable<ChatResponseUpdate> StreamA2ui([EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "<a2ui>\nroot = Text(\"A2UI Surface\")\n</a2ui>");
        }

        static async IAsyncEnumerable<ChatResponseUpdate> StreamIntelligentUi([EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, [
                new FunctionCallContent("call_hybrid_1", IntelligentUiConstants.ToolName, new Dictionary<string, object?>
                {
                    ["initialHeight"] = 360,
                    ["css"] = "div{color:blue}",
                    ["html"] = "<div>Intelligent UI Widget</div>",
                }),
            ]);
        }

        static async IAsyncEnumerable<ChatResponseUpdate> StreamText([EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "Direct plain text answer.");
        }
    }

    private static async Task<List<JsonObject>> PostAndParseSseAsync(HttpClient client, JsonObject body)
    {
        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var raw = await resp.Content.ReadAsStringAsync();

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
    public async Task WidgetAndA2uiAgents_IncludeExtraContextFromRunOptions()
    {
        var ct = TestContext.Current.CancellationToken;
        const string extra = "Active MCP App UI state: [flags:open_flags] dark-mode enabled";
        var seen = new List<string>();

        var catalog = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var generator = new A2uiGenerator([new CatalogConfig(catalog)]);
        var registry = new ActiveRunRegistry();

        var recordingClient = new ScriptedChatClient((messages, _, _) =>
        {
            seen.AddRange(messages.Select(m => m.Text));
            return Empty();

            static async IAsyncEnumerable<ChatResponseUpdate> Empty()
            {
                await Task.Yield();
                yield return new ChatResponseUpdate(ChatRole.Assistant, "ok");
            }
        });

        var runOptions = new ChatClientAgentRunOptions(new ChatOptions
        {
            AdditionalProperties = new AdditionalPropertiesDictionary
            {
                [AguiConversationInspector.ExtraContextPropertyKey] = extra,
            },
        });
        var userMessage = new ChatMessage(ChatRole.User, "Build me a dashboard");

        var widgetAgent = new IntelligentUiWidgetAguiAgent(
            recordingClient,
            new IntelligentUiWidgetAguiAgentOptions { EmitToolCallEvents = false },
            registry);
        await foreach (var _ in widgetAgent.RunStreamingAsync([userMessage], options: runOptions, cancellationToken: ct)) { }
        seen.Should().Contain(t => t.Contains(extra, StringComparison.Ordinal), "the widget agent rebuilds its prompt from RunAgentInput");

        seen.Clear();
        var a2uiAgent = new A2uiAguiAgent(
            recordingClient.AsBuilder().UseA2ui(generator).Build(),
            new A2uiAguiAgentOptions { Catalog = catalog },
            registry);
        await foreach (var _ in a2uiAgent.RunStreamingAsync([userMessage], options: runOptions, cancellationToken: ct)) { }
        seen.Should().Contain(t => t.Contains(extra, StringComparison.Ordinal), "the A2UI agent rebuilds its prompt from RunAgentInput");

        foreach (var mode in new[] { PresentationMode.Text, PresentationMode.McpApp })
        {
            seen.Clear();
            var hybridAgent = new IntelligentUiAguiAgent(
                a2uiAgent,
                widgetAgent,
                recordingClient,
                new FixedPresentationRouter(mode, source: "test"),
                new IntelligentUiAguiAgentOptions { EmitRoutingEvent = false },
                registry);
            await foreach (var _ in hybridAgent.RunStreamingAsync([userMessage], options: runOptions, cancellationToken: ct)) { }
            seen.Should().Contain(
                t => t.Contains(extra, StringComparison.Ordinal),
                $"the hybrid {mode} rail rebuilds its prompt from RunAgentInput");
        }
    }

    [Fact]
    public async Task HybridAgent_RoutesAcrossTextA2uiIntelligentUiAndExplicitRailOverrides()
    {
        var router = new RecordingRouter(ctx =>
        {
            if (ctx.LatestUserPrompt.Contains("3D", StringComparison.OrdinalIgnoreCase))
            {
                return PresentationDecision.IntelligentUi("interactive_diagram", source: "test-router");
            }

            if (ctx.LatestUserPrompt.Contains("table", StringComparison.OrdinalIgnoreCase))
            {
                return PresentationDecision.A2ui("table", source: "test-router");
            }

            return PresentationDecision.Text(source: "test-router");
        });

        var (app, client) = await CreateHybridHostAsync(router);
        await using var _ = app;
        using var __ = client;

        // 1. Router -> Text
        var textEvents = await PostAndParseSseAsync(client, new JsonObject
        {
            ["threadId"] = "hyb-1",
            ["runId"] = "r-text",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "What is 2 + 2?" },
            },
        });
        textEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "CUSTOM" &&
            e["name"]!.GetValue<string>() == IntelligentUiConstants.RoutingEventName &&
            e["value"]!["mode"]!.GetValue<string>() == "text");
        textEvents.Should().Contain(e => e["type"]!.GetValue<string>() == "TEXT_MESSAGE_CONTENT");

        // 2. Router -> A2UI
        var a2uiEvents = await PostAndParseSseAsync(client, new JsonObject
        {
            ["threadId"] = "hyb-2",
            ["runId"] = "r-a2ui",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Compare plans in a table" },
            },
        });
        a2uiEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
            e["activityType"]!.GetValue<string>() == A2uiSurfaceEnvelopeOptions.DefaultActivityType);

        // 3. Router -> Intelligent UI
        var widgetEvents = await PostAndParseSseAsync(client, new JsonObject
        {
            ["threadId"] = "hyb-3",
            ["runId"] = "r-iui",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Explain 3D airplane axes" },
            },
        });
        widgetEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
            e["activityType"]!.GetValue<string>() == IntelligentUiConstants.ActivityType);

        router.CallCount.Should().Be(3);

        // 4. Explicit forwardedProps.rail = "intelligent-ui" bypasses router
        var forcedEvents = await PostAndParseSseAsync(client, new JsonObject
        {
            ["threadId"] = "hyb-4",
            ["runId"] = "r-forced",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "What is 2 + 2?" },
            },
            ["forwardedProps"] = new JsonObject { ["rail"] = "intelligent-ui" },
        });
        router.CallCount.Should().Be(3, "explicit rail override must bypass IPresentationRouter");
        forcedEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "CUSTOM" &&
            e["name"]!.GetValue<string>() == IntelligentUiConstants.RoutingEventName &&
            e["value"]!["source"]!.GetValue<string>() == "explicit" &&
            e["value"]!["mode"]!.GetValue<string>() == "open_generative_ui");
        forcedEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
            e["activityType"]!.GetValue<string>() == IntelligentUiConstants.ActivityType);
    }

    [Fact]
    public async Task HybridAgent_StickyA2ui_BypassesRouterOnlyForExplicitTargets()
    {
        var seenHasPrior = new List<bool>();
        var router = new RecordingRouter(ctx =>
        {
            seenHasPrior.Add(ctx.HasPriorA2uiSurface);
            return PresentationDecision.IntelligentUi("interactive_diagram", source: "test-router");
        });

        var (app, client) = await CreateHybridHostAsync(router);
        await using var _ = app;
        using var __ = client;

        static JsonObject PriorA2uiActivityMessage(string surfaceId) => new()
        {
            ["id"] = $"a2ui:{surfaceId}",
            ["role"] = "activity",
            ["activityType"] = A2uiSurfaceEnvelopeOptions.DefaultActivityType,
            ["content"] = new JsonObject
            {
                ["surfaceId"] = surfaceId,
                ["operations"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["version"] = "1.0",
                        ["createSurface"] = new JsonObject
                        {
                            ["surfaceId"] = surfaceId,
                            ["components"] = new JsonArray
                            {
                                new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "Prior" },
                            },
                        },
                    },
                },
            },
        };

        // 1. Generic edit-intent verb ("add a", "change") with a prior A2UI surface must STILL hit the router
        //    with HasPriorA2uiSurface = true instead of forcing sticky-a2ui.
        var newVisEvents = await PostAndParseSseAsync(client, new JsonObject
        {
            ["threadId"] = "sticky-1",
            ["runId"] = "r-new-vis",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Show Q1 KPIs" },
                PriorA2uiActivityMessage("ui-prior-1"),
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Make it an interactive 3D solar system and add a speed slider" },
            },
        });
        router.CallCount.Should().Be(1);
        seenHasPrior.Should().Equal([true]);
        newVisEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "CUSTOM" &&
            e["name"]!.GetValue<string>() == IntelligentUiConstants.RoutingEventName &&
            e["value"]!["source"]!.GetValue<string>() == "test-router" &&
            e["value"]!["mode"]!.GetValue<string>() == "open_generative_ui");

        // 2. Explicitly naming the prior surface ID keeps sticky-a2ui.
        var namedEvents = await PostAndParseSseAsync(client, new JsonObject
        {
            ["threadId"] = "sticky-2",
            ["runId"] = "r-named",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Show Q1 KPIs" },
                PriorA2uiActivityMessage("ui-prior-1"),
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Update ui-prior-1 to include Q2" },
            },
        });
        router.CallCount.Should().Be(1, "explicit surface ID reference should stay sticky on A2UI");
        namedEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "CUSTOM" &&
            e["name"]!.GetValue<string>() == IntelligentUiConstants.RoutingEventName &&
            e["value"]!["source"]!.GetValue<string>() == "sticky-a2ui");

        // 3. Explicit forwardedProps.a2ui.action keeps sticky-a2ui.
        var actionEvents = await PostAndParseSseAsync(client, new JsonObject
        {
            ["threadId"] = "sticky-3",
            ["runId"] = "r-action",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Click refresh" },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["a2ui"] = new JsonObject { ["surfaceId"] = "ui-prior-1" },
            },
        });
        router.CallCount.Should().Be(1, "explicit forwardedProps.a2ui target should stay sticky on A2UI");
        actionEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "CUSTOM" &&
            e["name"]!.GetValue<string>() == IntelligentUiConstants.RoutingEventName &&
            e["value"]!["source"]!.GetValue<string>() == "sticky-a2ui");
    }
}
