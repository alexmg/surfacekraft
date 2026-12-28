using System.Text.Json.Nodes;
using AwesomeAssertions;
using Xunit;

namespace Surfacekraft.A2ui.AgentSdk.A2a.Tests;

public sealed class MultiRailA2aTests
{
    [Fact]
    public void IntelligentUiA2a_BuildsExtensionNegotiatesAndCreatesIsolatedDataParts()
    {
        var ext = IntelligentUiA2a.GetAgentExtension(["getQuote"]);
        ext.Uri.Should().Be(IntelligentUiA2a.ExtensionUri);
        ext.Params.Should().ContainKey("hostFunctions");

        IntelligentUiA2a.TryActivate([IntelligentUiA2a.ExtensionUri]).Should().BeTrue();
        IntelligentUiA2a.TryActivate(["https://example.com/other"]).Should().BeFalse();

        var original = new JsonObject { ["title"] = "Chart", ["html"] = "<div>1</div>" };
        var part = IntelligentUiA2a.CreatePart(original, widgetId: "w-42");
        original["title"] = "Mutated";

        IntelligentUiA2a.IsIntelligentUiPart(part).Should().BeTrue();
        part.Metadata[A2uiA2a.MimeTypeKey].Should().Be(IntelligentUiA2a.MimeType);
        part.Metadata[IntelligentUiA2a.WidgetIdKey].Should().Be("w-42");
        part.Data["title"]!.GetValue<string>().Should().Be("Chart");

        // Does not cross-match MCP Apps
        var genericPart = new A2uiDataPart(part.Data, part.Metadata);
        IntelligentUiA2a.IsIntelligentUiPart(genericPart).Should().BeTrue();
        McpAppsA2a.IsMcpAppPart(genericPart).Should().BeFalse();
        A2uiA2a.IsA2uiPart(genericPart).Should().BeFalse();
    }

    [Fact]
    public void McpAppsA2a_BuildsExtensionNegotiatesAndCreatesIsolatedDataParts()
    {
        var ext = McpAppsA2a.GetAgentExtension();
        ext.Uri.Should().Be(McpAppsA2a.ExtensionUri);
        ext.Params.Should().ContainKey("resourceSchemes");

        McpAppsA2a.TryActivate([McpAppsA2a.ExtensionUri]).Should().BeTrue();
        McpAppsA2a.TryActivate(["https://example.com/other"]).Should().BeFalse();

        var original = new JsonObject { ["resourceUri"] = "ui://flags/console" };
        var part = McpAppsA2a.CreatePart(original, appId: "app-99");
        original["resourceUri"] = "ui://mutated";

        McpAppsA2a.IsMcpAppPart(part).Should().BeTrue();
        part.Metadata[A2uiA2a.MimeTypeKey].Should().Be(McpAppsA2a.MimeType);
        part.Metadata[McpAppsA2a.AppIdKey].Should().Be("app-99");
        part.Data["resourceUri"]!.GetValue<string>().Should().Be("ui://flags/console");

        var genericPart = new A2uiDataPart(part.Data, part.Metadata);
        McpAppsA2a.IsMcpAppPart(genericPart).Should().BeTrue();
        IntelligentUiA2a.IsIntelligentUiPart(genericPart).Should().BeFalse();
        A2uiA2a.IsA2uiPart(genericPart).Should().BeFalse();
    }
}
