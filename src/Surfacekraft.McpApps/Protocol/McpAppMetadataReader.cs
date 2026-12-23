using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Protocol;

namespace Surfacekraft.McpApps;

/// <summary>
/// AOT-safe metadata reader and capability helper for MCP Apps (<c>io.modelcontextprotocol/ui</c>),
/// supporting both modern nested <c>_meta.ui</c> and legacy flat <c>_meta["ui/resourceUri"]</c> descriptors.
/// </summary>
public static class McpAppMetadataReader
{
    /// <summary>
    /// Attempts to read MCP Apps UI metadata from an MCP <see cref="Tool"/>'s <see cref="Tool.Meta"/>.
    /// </summary>
    public static bool TryReadToolMetadata(Tool? tool, out McpAppToolMetadata? metadata) =>
        TryReadToolMetadata(tool?.Meta, out metadata);

    /// <summary>
    /// Attempts to read MCP Apps UI metadata from a raw <c>_meta</c> <see cref="JsonObject"/>.
    /// Supports both modern nested <c>_meta.ui.resourceUri</c> and legacy flat <c>_meta["ui/resourceUri"]</c>.
    /// </summary>
    public static bool TryReadToolMetadata(JsonObject? meta, out McpAppToolMetadata? metadata)
    {
        metadata = null;
        if (meta is null)
        {
            return false;
        }

        if (meta.TryGetPropertyValue(McpAppConstants.UiMetaKey, out var uiNode) &&
            uiNode is JsonObject uiObj)
        {
            var resourceUri = TryGetString(uiObj, "resourceUri")?.Trim();
            if (IsValidUiResourceUri(resourceUri))
            {
                var visibility = NormalizeVisibility(TryGetStringList(uiObj, "visibility"));
                metadata = new McpAppToolMetadata(resourceUri!, visibility, IsLegacyFormat: false);
                return true;
            }
        }

        if (meta.TryGetPropertyValue(McpAppConstants.LegacyResourceUriMetaKey, out var legacyNode) &&
            legacyNode is JsonValue legacyVal &&
            legacyVal.TryGetValue<string>(out var legacyUri))
        {
            var trimmed = legacyUri?.Trim();
            if (IsValidUiResourceUri(trimmed))
            {
                metadata = new McpAppToolMetadata(trimmed!, [], IsLegacyFormat: true);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Reads MCP Apps resource metadata (<c>_meta.ui</c>) from a <see cref="JsonObject"/>.
    /// </summary>
    public static McpAppResourceMetadata ReadResourceMetadata(JsonObject? meta)
    {
        if (meta is null ||
            !meta.TryGetPropertyValue(McpAppConstants.UiMetaKey, out var uiNode) ||
            uiNode is not JsonObject uiObj)
        {
            return McpAppResourceMetadata.Empty;
        }

        McpUiResourceCsp? csp = null;
        if (uiObj["csp"] is JsonObject cspObj)
        {
            csp = new McpUiResourceCsp
            {
                ConnectDomains = TryGetStringList(cspObj, "connectDomains"),
                ResourceDomains = TryGetStringList(cspObj, "resourceDomains"),
                FrameDomains = TryGetStringList(cspObj, "frameDomains"),
                BaseUris = TryGetStringList(cspObj, "baseUris"),
            };
        }

        var permissions = new List<string>();
        if (uiObj["permissions"] is JsonObject permObj)
        {
            var allowList = TryGetStringList(permObj, "allow");
            if (allowList is { Count: > 0 })
            {
                foreach (var p in allowList)
                {
                    var trimmed = p.Trim();
                    if (!string.IsNullOrEmpty(trimmed) &&
                        !permissions.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
                    {
                        permissions.Add(trimmed);
                    }
                }
            }
        }

        var domain = TryGetString(uiObj, "domain")?.Trim();
        var prefersBorder = uiObj["prefersBorder"] is JsonValue pbVal && pbVal.TryGetValue<bool>(out var pb)
            ? pb
            : true;

        return new McpAppResourceMetadata(
            Csp: csp,
            Permissions: permissions,
            Domain: string.IsNullOrEmpty(domain) ? null : domain,
            PrefersBorder: prefersBorder);
    }

    /// <summary>
    /// Validates that <paramref name="uri"/> is a well-formed absolute <c>ui://</c> resource URI.
    /// </summary>
    public static bool IsValidUiResourceUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return false;
        }

        var trimmed = uri.Trim();
        foreach (var ch in trimmed)
        {
            if (char.IsWhiteSpace(ch) || char.IsControl(ch))
            {
                return false;
            }
        }

        return Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) &&
               string.Equals(parsed.Scheme, McpAppConstants.UiUriScheme, StringComparison.OrdinalIgnoreCase) &&
               !string.IsNullOrWhiteSpace(parsed.Host);
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="mimeType"/> matches <c>text/html;profile=mcp-app</c>
    /// (allowing optional whitespace around the semicolon).
    /// </summary>
    public static bool IsMcpAppHtmlMimeType(string? mimeType)
    {
        if (string.IsNullOrWhiteSpace(mimeType))
        {
            return false;
        }

        var parts = mimeType.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2 || !string.Equals(parts[0], "text/html", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        for (var i = 1; i < parts.Length; i++)
        {
            if (string.Equals(parts[i], "profile=mcp-app", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(parts[i], "profile=\"mcp-app\"", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Creates an MCP <see cref="ClientCapabilities"/> instance advertising support for
    /// <c>io.modelcontextprotocol/ui</c> with <c>text/html;profile=mcp-app</c>.
    /// </summary>
    public static ClientCapabilities CreateClientCapabilities()
    {
        var mimeTypes = new JsonArray
        {
            (JsonNode?)JsonValue.Create(McpAppConstants.HtmlMimeType),
        };
        var capObj = new JsonObject
        {
            ["mimeTypes"] = mimeTypes,
        };
        using var doc = JsonDocument.Parse(capObj.ToJsonString());
        var capElement = doc.RootElement.Clone();

        return new ClientCapabilities
        {
            Extensions = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [McpAppConstants.ExtensionId] = capElement,
            },
        };
    }

    private static string? TryGetString(JsonObject obj, string key) =>
        obj[key] is JsonValue val && val.TryGetValue<string>(out var s) ? s : null;

    private static List<string>? TryGetStringList(JsonObject obj, string key)
    {
        if (obj[key] is not JsonArray arr || arr.Count == 0)
        {
            return null;
        }

        var list = new List<string>(arr.Count);
        foreach (var item in arr)
        {
            if (item is JsonValue val && val.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s))
            {
                list.Add(s);
            }
        }

        return list.Count > 0 ? list : null;
    }

    private static IReadOnlyList<string> NormalizeVisibility(IList<string>? visibility)
    {
        if (visibility is null || visibility.Count == 0)
        {
            return [];
        }

        var list = new List<string>(visibility.Count);
        foreach (var entry in visibility)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                continue;
            }

            var trimmed = entry.Trim().ToLowerInvariant();
            if (!list.Contains(trimmed, StringComparer.Ordinal))
            {
                list.Add(trimmed);
            }
        }

        return list;
    }
}
