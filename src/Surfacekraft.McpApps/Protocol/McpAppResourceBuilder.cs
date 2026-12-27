using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Protocol;

namespace Surfacekraft.McpApps;

/// <summary>
/// Server-side authoring helpers built on <see cref="ModelContextProtocol.Extensions.Apps.McpApps"/>
/// for constructing <c>ui://</c> MCP App HTML resources and <see cref="McpUiResourceMeta"/> descriptors.
/// </summary>
public static class McpAppResourceBuilder
{
    /// <summary>
    /// Creates an <see cref="McpUiResourceMeta"/> instance with optional CSP allowlists,
    /// sandbox permissions, dedicated domain, and visual border preference.
    /// </summary>
    public static McpUiResourceMeta CreateResourceMeta(
        McpUiResourceCsp? csp = null,
        IReadOnlyList<string>? permissions = null,
        string? domain = null,
        bool? prefersBorder = null)
    {
        return new McpUiResourceMeta
        {
            Csp = csp,
            Permissions = permissions is { Count: > 0 }
                ? new McpUiResourcePermissions { Allow = permissions.ToList() }
                : null,
            Domain = string.IsNullOrWhiteSpace(domain) ? null : domain.Trim(),
            PrefersBorder = prefersBorder,
        };
    }

    /// <summary>
    /// Creates a <see cref="TextResourceContents"/> payload for a <c>ui://</c> MCP App HTML bundle
    /// with MIME type <c>text/html;profile=mcp-app</c> and optional <c>_meta.ui</c> metadata.
    /// </summary>
    public static TextResourceContents CreateHtmlResource(
        string uri,
        string html,
        McpUiResourceMeta? uiMeta = null)
    {
        if (!McpAppMetadataReader.IsValidUiResourceUri(uri))
        {
            throw new ArgumentException($"MCP App resource URI '{uri}' must be a valid absolute ui:// URI.", nameof(uri));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(html);

        JsonObject? meta = null;
        if (uiMeta is not null)
        {
            var uiObj = SerializeResourceMeta(uiMeta);
            if (uiObj.Count > 0)
            {
                meta = new JsonObject
                {
                    [McpAppConstants.UiMetaKey] = uiObj,
                };
            }
        }

        return new TextResourceContents
        {
            Uri = uri.Trim(),
            MimeType = McpAppConstants.HtmlMimeType,
            Text = html,
            Meta = meta,
        };
    }

    private static JsonObject SerializeResourceMeta(McpUiResourceMeta uiMeta)
    {
        var uiObj = new JsonObject();
        if (uiMeta.Csp is { } csp)
        {
            var cspObj = new JsonObject();
            AddStringList(cspObj, "connectDomains", csp.ConnectDomains);
            AddStringList(cspObj, "resourceDomains", csp.ResourceDomains);
            AddStringList(cspObj, "frameDomains", csp.FrameDomains);
            AddStringList(cspObj, "baseUris", csp.BaseUris);
            if (cspObj.Count > 0)
            {
                uiObj["csp"] = cspObj;
            }
        }

        if (uiMeta.Permissions?.Allow is { Count: > 0 } allow)
        {
            var permObj = new JsonObject();
            AddStringList(permObj, "allow", allow);
            if (permObj.Count > 0)
            {
                uiObj["permissions"] = permObj;
            }
        }

        if (!string.IsNullOrWhiteSpace(uiMeta.Domain))
        {
            uiObj["domain"] = uiMeta.Domain.Trim();
        }

        if (uiMeta.PrefersBorder.HasValue)
        {
            uiObj["prefersBorder"] = uiMeta.PrefersBorder.Value;
        }

        return uiObj;
    }

    private static void AddStringList(JsonObject target, string key, IList<string>? values)
    {
        if (values is null || values.Count == 0)
        {
            return;
        }

        var arr = new JsonArray();
        foreach (var v in values)
        {
            if (!string.IsNullOrWhiteSpace(v))
            {
                arr.Add((JsonNode?)JsonValue.Create(v.Trim()));
            }
        }

        if (arr.Count > 0)
        {
            target[key] = arr;
        }
    }
}
