using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.IntelligentUi.Hosting.AgUi;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class PresentationRouterTests
{
    private sealed class StaticResponseChatClient(string reply) : IChatClient
    {
        public ChatOptions? LastOptions { get; private set; }
        public IReadOnlyList<ChatMessage>? LastMessages { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            LastMessages = messages.ToList();
            LastOptions = options;
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public string? LastAuthorization { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastAuthorization = request.Headers.Authorization?.ToString();
            LastBody = request.Content is not null
                ? await request.Content.ReadAsStringAsync(cancellationToken)
                : null;
            return handler(request);
        }
    }

    [Fact]
    public async Task FixedPresentationRouter_ReturnsConfiguredDecision()
    {
        var router = new FixedPresentationRouter(PresentationMode.IntelligentUi, "calculator");
        var decision = await router.RouteAsync(new PresentationRoutingContext { LatestUserPrompt = "Split bill" });

        decision.Mode.Should().Be(PresentationMode.IntelligentUi);
        decision.ModeWireName.Should().Be("open_generative_ui");
        decision.VisualizationKind.Should().Be("calculator");
        decision.Confidence.Should().Be(1.0);
    }

    [Fact]
    public async Task ChatClientPresentationRouter_ParsesStructuredJsonAndFallsBackOnInvalidOutput()
    {
        var okClient = new StaticResponseChatClient(
            """{"mode":"open_generative_ui","visualization":"interactive_diagram","confidence":0.93,"guidance":"Add pitch/roll/yaw sliders."}""");
        var okRouter = new ChatClientPresentationRouter(okClient);
        var decision = await okRouter.RouteAsync(new PresentationRoutingContext
        {
            LatestUserPrompt = "Explain 3D airplane pitch roll yaw",
            CatalogSummary = "Cards, tables, forms",
        });

        decision.Mode.Should().Be(PresentationMode.IntelligentUi);
        decision.VisualizationKind.Should().Be("interactive_diagram");
        decision.Confidence.Should().BeApproximately(0.93, 0.001);
        decision.Source.Should().Be("chat-client");
        decision.Guidance.Should().Be("Add pitch/roll/yaw sliders.");
        okClient.LastOptions.Should().NotBeNull();
        okClient.LastOptions!.Temperature.Should().BeNull();
        okClient.LastOptions!.MaxOutputTokens.Should().BeNull();

        var configuredClient = new StaticResponseChatClient(
            """{"mode":"a2ui","visualization":"table","confidence":0.9}""");
        var configuredRouter = new ChatClientPresentationRouter(
            configuredClient,
            configureChatOptions: (ctx, opts) =>
            {
                opts.AdditionalProperties ??= [];
                opts.AdditionalProperties["surfacekraft.provider_id"] = "selected-provider";
            });
        var configuredDecision = await configuredRouter.RouteAsync(new PresentationRoutingContext
        {
            LatestUserPrompt = "Show a table",
            HasPriorA2uiSurface = true,
        });
        configuredDecision.Mode.Should().Be(PresentationMode.A2ui);
        configuredClient.LastOptions!.AdditionalProperties!["surfacekraft.provider_id"].Should().Be("selected-provider");
        configuredClient.LastMessages!.Last().Text.Should().Contain("Prior A2UI surface in conversation: yes");

        var badClient = new StaticResponseChatClient("not json at all");
        var badRouter = new ChatClientPresentationRouter(badClient, fallbackMode: PresentationMode.A2ui);
        var fallback = await badRouter.RouteAsync(new PresentationRoutingContext { LatestUserPrompt = "Show KPIs" });

        fallback.Mode.Should().Be(PresentationMode.A2ui);
        fallback.Source.Should().Be("chat-client-fallback");
    }

    [Fact]
    public async Task JevPresentationRouter_MapsTextTableAndChartsCorrectly()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                {
                  "answers": {
                    "visualization": {
                      "type": "choice",
                      "choice": "table",
                      "confidence": 0.91,
                      "probabilities": { "table": 0.91, "text": 0.09 }
                    }
                  }
                }
                """, Encoding.UTF8, "application/json"),
        });

        using var http = new HttpClient(handler);
        var router = new JevPresentationRouter(http, new JevPresentationRouterOptions
        {
            ApiKey = "test-jev-key",
        });

        var decision = await router.RouteAsync(new PresentationRoutingContext
        {
            LatestUserPrompt = "Compare pricing plans",
            RecentMessages = [new PresentationRoutingMessage("human", "Compare pricing plans")],
        });

        handler.LastAuthorization.Should().Be("Bearer test-jev-key");
        handler.LastBody.Should().Contain("\"jev-latest\"");
        decision.Mode.Should().Be(PresentationMode.A2ui);
        decision.VisualizationKind.Should().Be("table");
        decision.Source.Should().Be("jev");
        decision.Confidence.Should().BeApproximately(0.91, 0.001);

        // Non-table visuals map to IntelligentUi
        var chartDecision = JevPresentationRouter.ParseDecision("""
            {
              "answers": {
                "visualization": {
                  "type": "choice",
                  "choice": "calculator",
                  "confidence": 0.88,
                  "probabilities": { "calculator": 0.88 }
                }
              }
            }
            """);
        chartDecision.Mode.Should().Be(PresentationMode.IntelligentUi);
        chartDecision.VisualizationKind.Should().Be("calculator");
    }

    [Fact]
    public async Task ChatClientPresentationRouter_RoutesToMcpAppWhenConnectedToolsMatch()
    {
        var mcpClient = new StaticResponseChatClient(
            """{"mode":"mcp_apps","visualization":"mcp_app","confidence":0.95,"guidance":"Call list_flags."}""");
        var router = new ChatClientPresentationRouter(mcpClient);
        var decision = await router.RouteAsync(new PresentationRoutingContext
        {
            LatestUserPrompt = "Toggle my prod feature flags",
            AvailableMcpAppTools =
            [
                new McpAppRoutingToolHint("list_flags", "Inspect and toggle feature flags", "Feature Flags Demo"),
            ],
        });

        decision.Mode.Should().Be(PresentationMode.McpApp);
        decision.ModeWireName.Should().Be("mcp_apps");
        decision.VisualizationKind.Should().Be("mcp_app");
        mcpClient.LastMessages!.Last().Text.Should().Contain("list_flags (Feature Flags Demo)");
    }

    [Fact]
    public void CatalogSummaryBuilderAndJevCatalogMapping_DeriveCapabilitiesAutomatically()
    {
        var catalog = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var summary = A2uiCatalogSummaryBuilder.Build(catalog, macroNames: ["MetricStrip", "HeroBanner"], maxChars: 600);

        summary.Length.Should().BeLessThanOrEqualTo(600);
        summary.Should().Contain(catalog.CatalogId);
        summary.Should().Contain("Macros: HeroBanner, MetricStrip");
        summary.Should().Contain("Components:");

        var jevOptions = new JevPresentationRouterOptions().WithA2uiCatalog(catalog);
        jevOptions.VisualizationModeMap["bar_chart"] = PresentationMode.A2ui;

        var barDecision = JevPresentationRouter.ParseDecision("""
            {
              "answers": {
                "visualization": {
                  "type": "choice",
                  "choice": "bar_chart",
                  "confidence": 0.9
                }
              }
            }
            """, jevOptions);
        barDecision.Mode.Should().Be(PresentationMode.A2ui);
    }
}
