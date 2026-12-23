using System.Text.Json.Nodes;
using AwesomeAssertions;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Protocol;
using McpAppsSdk = ModelContextProtocol.Extensions.Apps.McpApps;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpAppProtocolTests
{
    [Fact]
    public void MetadataReader_ReadsModernNestedAndLegacyFlatResourceUri()
    {
        var modernTool = new Tool
        {
            Name = "show_metrics",
            Meta = new JsonObject
            {
                ["ui"] = new JsonObject
                {
                    ["resourceUri"] = "ui://analytics/metrics.html",
                    ["visibility"] = new JsonArray
                    {
                        (JsonNode?)JsonValue.Create("model"),
                        (JsonNode?)JsonValue.Create("app"),
                    },
                },
            },
        };

        McpAppMetadataReader.TryReadToolMetadata(modernTool, out var modern).Should().BeTrue();
        modern!.ResourceUri.Should().Be("ui://analytics/metrics.html");
        modern.IsLegacyFormat.Should().BeFalse();
        modern.IsVisibleToModel.Should().BeTrue();
        modern.IsVisibleToApp.Should().BeTrue();

        var legacyTool = new Tool
        {
            Name = "legacy_chart",
            Meta = new JsonObject
            {
                ["ui/resourceUri"] = "ui://charts/revenue",
            },
        };

        McpAppMetadataReader.TryReadToolMetadata(legacyTool, out var legacy).Should().BeTrue();
        legacy!.ResourceUri.Should().Be("ui://charts/revenue");
        legacy.IsLegacyFormat.Should().BeTrue();
        legacy.IsVisibleToApp.Should().BeTrue();

        var nonUiTool = new Tool
        {
            Name = "invalid_scheme",
            Meta = new JsonObject
            {
                ["ui"] = new JsonObject { ["resourceUri"] = "https://evil.example/app.html" },
            },
        };
        McpAppMetadataReader.TryReadToolMetadata(nonUiTool, out _).Should().BeFalse();
    }

    [Fact]
    public void MetadataReader_CreatesClientCapabilitiesRecognizedByOfficialSdk()
    {
        var caps = McpAppMetadataReader.CreateClientCapabilities();
        var uiCap = McpAppsSdk.GetUiCapability(caps);

        uiCap.Should().NotBeNull();
        uiCap!.MimeTypes.Should().Contain(McpAppConstants.HtmlMimeType);
        McpAppMetadataReader.IsMcpAppHtmlMimeType("text/html; profile=mcp-app").Should().BeTrue();
        McpAppMetadataReader.IsMcpAppHtmlMimeType("text/html").Should().BeFalse();
    }

    [Fact]
    public void ResourceBuilder_AndCspBuilder_SanitizeOriginsPermissionsAndValidatePayloads()
    {
        var meta = McpAppResourceBuilder.CreateResourceMeta(
            csp: new McpUiResourceCsp
            {
                ConnectDomains = ["https://api.example.com/v1", "http://insecure.example.com", "https://*.wildcard.com"],
                ResourceDomains = ["https://cdn.example.com:8443/lib.js"],
            },
            permissions: ["clipboard-write", "payment"],
            prefersBorder: false);

        var resource = McpAppResourceBuilder.CreateHtmlResource(
            "ui://demo/dashboard.html",
            "<!doctype html><html><body>OK</body></html>",
            meta);

        resource.MimeType.Should().Be(McpAppConstants.HtmlMimeType);
        var parsedMeta = McpAppMetadataReader.ReadResourceMetadata(resource.Meta);
        parsedMeta.PrefersBorder.Should().BeFalse();

        var cspResult = McpAppCspBuilder.Build(parsedMeta);
        cspResult.HasErrors.Should().BeFalse();
        cspResult.Policy.Should().Contain("connect-src https://api.example.com");
        cspResult.Policy.Should().Contain("script-src 'unsafe-inline' https://cdn.example.com:8443");
        cspResult.Policy.Should().NotContain("insecure.example.com");
        cspResult.Policy.Should().NotContain("wildcard.com");
        cspResult.AllowedPermissions.Should().Equal(["clipboard-write"]);
        cspResult.Issues.Should().Contain(i => i.Code == McpAppConstants.DiagnosticInvalidCspOrigin);
        cspResult.Issues.Should().Contain(i => i.Code == McpAppConstants.DiagnosticDisallowedPermission);

        var emptyIssues = McpAppCspBuilder.ValidateResourcePayload("http://bad", "   ");
        emptyIssues.Should().Contain(i => i.Code == McpAppConstants.DiagnosticInvalidResourceUri);
        emptyIssues.Should().Contain(i => i.Code == McpAppConstants.DiagnosticEmptyHtml);

        McpAppCspBuilder.TryValidateOpenLinkUrl("https://surfacekraft.dev/docs", allowHttp: false, out var okUri, out _).Should().BeTrue();
        okUri!.Host.Should().Be("surfacekraft.dev");
        McpAppCspBuilder.TryValidateOpenLinkUrl("javascript:alert(1)", allowHttp: false, out _, out var linkIssue).Should().BeFalse();
        linkIssue!.Code.Should().Be(McpAppConstants.DiagnosticDisallowedOpenLink);

        McpAppCspBuilder.ClampHeight(10).Should().Be(McpAppConstants.MinHeightPx);
        McpAppCspBuilder.ClampHeight(9999).Should().Be(McpAppConstants.MaxHeightPx);
    }
}
