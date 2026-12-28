using System.Text.Json.Nodes;
using AwesomeAssertions;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Xunit;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework.Tests;

public sealed class SurfacekraftMultiRailAgentTests
{
    [Fact]
    public void SurfacekraftAgentBuilder_ExposesTheConfiguredPresentationRouter()
    {
        var router = new StubRouter();
        var builder = new SurfacekraftAgentBuilder().WithIntelligentUi().WithPresentationRouter(router);

        builder.PresentationRouter.Should().BeSameAs(router);
        new SurfacekraftAgentBuilder().PresentationRouter.Should().BeNull();
    }

    private sealed class StubRouter : Surfacekraft.IntelligentUi.IPresentationRouter
    {
        public Task<Surfacekraft.IntelligentUi.PresentationDecision> RouteAsync(
            Surfacekraft.IntelligentUi.PresentationRoutingContext context,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Surfacekraft.IntelligentUi.PresentationDecision.Text(source: "stub"));
    }

    [Fact]
    public void SurfacekraftAgentBuilder_ComposesAllThreeRailsIntoPromptAndA2aExtensions()
    {
        var builder = new SurfacekraftAgentBuilder()
            .WithA2ui(a2ui => a2ui
                .WithA2uiVersion(A2uiVersion.V10)
                .WithCatalog(Surfacekraft.A2ui.AgentSdk.BasicCatalog.BasicCatalog.GetConfig(A2uiVersion.V10))
                .WithRoleDescription("You are a unified Surfacekraft assistant."))
            .WithIntelligentUi(
                designSkill: "Prefer crisp high-contrast charts.",
                hostFunctions: ["getQuote", "exportCsv"])
            .WithMcpApps(
                toolHints: ["open_feature_flags_console", "open_sql_explorer"],
                serverSummary: "Connected to Feature Flags MCP App server.")
            .WithPresentationGuidance("Choose A2UI for structured forms/cards, Intelligent UI for charts, and MCP Apps for connected app tools.");

        var prompt = builder.BuildSystemPrompt();
        prompt.Should().Contain("You are a unified Surfacekraft assistant.");
        prompt.Should().Contain("Open Intelligent UI Rail");
        prompt.Should().Contain("getQuote, exportCsv");
        prompt.Should().Contain("MCP Apps Rail (SEP-1865)");
        prompt.Should().Contain("open_feature_flags_console, open_sql_explorer");
        prompt.Should().Contain("Presentation Routing");

        var extensions = builder.BuildA2aExtensions();
        extensions.Should().HaveCount(3);
        extensions.Select(e => e.Uri).Should().Contain(u => u.StartsWith(A2uiA2a.A2uiExtensionBaseUri, StringComparison.Ordinal));
        extensions.Select(e => e.Uri).Should().Contain(IntelligentUiA2a.ExtensionUri);
        extensions.Select(e => e.Uri).Should().Contain(McpAppsA2a.ExtensionUri);
    }

    [Fact]
    public void SurfacekraftSubagentMap_RoutesAllThreeRailsAndPreventsCrossSubagentCollisions()
    {
        var state = new Dictionary<string, object?>(StringComparer.Ordinal);

        // 1. A2UI surface ownership
        SurfacekraftSubagentMap.UpdateA2uiSurfaceOwner(
            new JsonObject { ["createSurface"] = new JsonObject { ["surfaceId"] = "surf-1" } },
            "forms-agent",
            state);
        A2uiSubagentMap.GetSubagentName("surf-1", state).Should().Be("forms-agent");

        // 2. Intelligent UI widget ownership
        SurfacekraftSubagentMap.RegisterWidgetOwner("widget-1", "charts-agent", state);
        var widgetPart = IntelligentUiA2a.CreatePart(new JsonObject { ["html"] = "<div>Chart</div>" }, widgetId: "widget-1");
        SurfacekraftSubagentMap.GetSubagentNameForWidgetPart(widgetPart, state).Should().Be("charts-agent");

        // Same subagent re-registering is idempotent; different subagent throws
        SurfacekraftSubagentMap.RegisterWidgetOwner("widget-1", "charts-agent", state);
        var collideWidget = () => SurfacekraftSubagentMap.RegisterWidgetOwner("widget-1", "other-agent", state);
        collideWidget.Should().Throw<SurfaceIdAlreadyExistsError>();

        // 3. MCP App ownership
        SurfacekraftSubagentMap.RegisterMcpAppOwner("app-1", "flags-agent", state);
        var appPart = McpAppsA2a.CreatePart(new JsonObject { ["toolName"] = "open_flags" }, appId: "app-1");
        SurfacekraftSubagentMap.GetSubagentNameForMcpAppPart(appPart, state).Should().Be("flags-agent");

        var collideApp = () => SurfacekraftSubagentMap.RegisterMcpAppOwner("app-1", "other-agent", state);
        collideApp.Should().Throw<SurfaceIdAlreadyExistsError>();
    }
}
