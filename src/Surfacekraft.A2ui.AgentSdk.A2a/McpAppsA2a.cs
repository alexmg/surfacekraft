using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.A2a;

/// <summary>
/// Helpers for negotiating the MCP Apps (SEP-1865) A2A extension and wrapping MCP App payloads in A2A data parts.
/// </summary>
public static class McpAppsA2a
{
    /// <summary>Canonical A2A extension URI advertising MCP Apps (SEP-1865 / <c>2026-01-26</c>) support.</summary>
    public const string ExtensionUri = "https://modelcontextprotocol.io/a2a-extension/mcp-apps/v2026-01-26";

    /// <summary>Canonical MIME type (<c>application/mcp-app+json</c>) for MCP Apps A2A data parts.</summary>
    public const string MimeType = "application/mcp-app+json";

    /// <summary>Metadata dictionary key storing an optional MCP App invocation identifier.</summary>
    public const string AppIdKey = "appId";

    /// <summary>Creates an <see cref="McpAppDataPart"/> wrapping a deep clone of <paramref name="payload"/>.</summary>
    public static McpAppDataPart CreatePart(JsonNode payload, string? appId = null)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var metadata = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [A2uiA2a.MimeTypeKey] = MimeType,
        };
        if (!string.IsNullOrWhiteSpace(appId))
        {
            metadata[AppIdKey] = appId.Trim();
        }

        return new McpAppDataPart(payload.DeepClone(), metadata);
    }

    /// <summary>Returns <see langword="true"/> when <paramref name="part"/> carries the MCP Apps MIME type.</summary>
    public static bool IsMcpAppPart(McpAppDataPart? part) =>
        part is not null &&
        part.Metadata.TryGetValue(A2uiA2a.MimeTypeKey, out var value) &&
        value is string mime &&
        string.Equals(mime, MimeType, StringComparison.Ordinal);

    /// <summary>Returns <see langword="true"/> when a generic <see cref="A2uiDataPart"/> carries the MCP Apps MIME type.</summary>
    public static bool IsMcpAppPart(A2uiDataPart? part) =>
        part is not null &&
        part.Metadata.TryGetValue(A2uiA2a.MimeTypeKey, out var value) &&
        value is string mime &&
        string.Equals(mime, MimeType, StringComparison.Ordinal);

    /// <summary>Builds an <see cref="A2uiAgentExtension"/> descriptor for an A2A AgentCard advertising MCP Apps.</summary>
    public static A2uiAgentExtension GetAgentExtension(IReadOnlyList<string>? supportedResourceSchemes = null)
    {
        var schemes = supportedResourceSchemes is { Count: > 0 } ? supportedResourceSchemes : ["ui"];
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["resourceSchemes"] = schemes,
        };

        return new A2uiAgentExtension(
            ExtensionUri,
            "Provides interactive SEP-1865 MCP Apps (ui:// resources and mediated bridge).",
            parameters);
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="requestedUris"/> contains <see cref="ExtensionUri"/>.</summary>
    public static bool TryActivate(IReadOnlyList<string> requestedUris)
    {
        ArgumentNullException.ThrowIfNull(requestedUris);
        return requestedUris.Any(static uri => string.Equals(uri, ExtensionUri, StringComparison.Ordinal));
    }
}
