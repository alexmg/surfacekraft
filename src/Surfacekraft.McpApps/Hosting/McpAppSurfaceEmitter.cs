using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.McpApps;

/// <summary>
/// Builds AG-UI <see cref="ActivitySnapshotEvent"/> and <see cref="ActivityDeltaEvent"/> frames
/// for MCP Apps (<c>activityType: "mcp-app"</c>), wrapped as <see cref="AgentResponseUpdate"/>
/// for pass-through by <c>MapAGUIServer</c>.
/// </summary>
public static class McpAppSurfaceEmitter
{
    /// <summary>
    /// Emits an AG-UI <see cref="ActivitySnapshotEvent"/> initializing an <c>mcp-app</c> surface
    /// with validated CSP, permissions, tool inputs, and inline or lazy-fetched HTML.
    /// </summary>
    public static AgentResponseUpdate ActivitySnapshot(
        McpAppInvocationRecord record,
        JsonObject? toolInput,
        McpAppHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(options);

        var htmlBytes = Encoding.UTF8.GetByteCount(record.Resource.Html);
        var inlineHtml = htmlBytes <= options.InlineHtmlMaxBytes;
        var prefix = options.RoutePrefix.TrimEnd('/');

        var permissionsArr = new JsonArray();
        foreach (var perm in record.Resource.Csp.AllowedPermissions)
        {
            permissionsArr.Add((JsonNode?)JsonValue.Create(perm));
        }

        var content = new JsonObject
        {
            ["appId"] = record.AppId,
            ["serverId"] = record.ServerId,
            ["serverName"] = record.ServerName,
            ["toolName"] = record.ToolName,
            ["resourceUri"] = record.Resource.ResourceUri,
            ["mimeType"] = record.Resource.MimeType,
            ["csp"] = record.Resource.Csp.Policy,
            ["permissions"] = permissionsArr,
            ["prefersBorder"] = record.Resource.Metadata.PrefersBorder,
            ["toolInput"] = toolInput?.DeepClone() ?? new JsonObject(),
            ["status"] = "loading",
            ["isError"] = false,
            ["bridgeBaseUrl"] = prefix,
        };

        if (inlineHtml)
        {
            content["html"] = record.Resource.Html;
            content["resourcePending"] = false;
        }
        else
        {
            content["resourcePending"] = true;
            content["resourceUrl"] = $"{prefix}/resource?appId={Uri.EscapeDataString(record.AppId)}";
        }

        var snapshotEvent = new ActivitySnapshotEvent
        {
            MessageId = McpAppConstants.FormatActivityMessageId(record.AppId),
            ActivityType = McpAppConstants.ActivityType,
            Content = ToJsonElement(content),
            Replace = true,
        };

        return A2uiSurfaceEmitter.WrapEvent(snapshotEvent);
    }

    /// <summary>
    /// Emits an AG-UI <see cref="ActivityDeltaEvent"/> delivering the completed MCP tool execution result
    /// to an already-initialized <c>mcp-app</c> surface.
    /// </summary>
    public static AgentResponseUpdate ToolResultDelta(
        string appId,
        JsonNode? toolResult,
        bool isError = false,
        string? errorMessage = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);

        var ops = new JsonArray
        {
            (JsonNode)new JsonObject
            {
                ["op"] = "replace",
                ["path"] = "/status",
                ["value"] = isError ? "error" : "ready",
            },
            (JsonNode)new JsonObject
            {
                ["op"] = "replace",
                ["path"] = "/isError",
                ["value"] = isError,
            },
            (JsonNode)new JsonObject
            {
                ["op"] = "add",
                ["path"] = "/toolResult",
                ["value"] = toolResult?.DeepClone() ?? new JsonObject(),
            },
        };

        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            ops.Add((JsonNode)new JsonObject
            {
                ["op"] = "add",
                ["path"] = "/error",
                ["value"] = errorMessage,
            });
        }

        var deltaEvent = new ActivityDeltaEvent
        {
            MessageId = McpAppConstants.FormatActivityMessageId(appId),
            ActivityType = McpAppConstants.ActivityType,
            Patch = ToJsonElement(ops),
        };

        return A2uiSurfaceEmitter.WrapEvent(deltaEvent);
    }

    private static JsonElement ToJsonElement(JsonNode node)
    {
        using var doc = JsonDocument.Parse(node.ToJsonString());
        return doc.RootElement.Clone();
    }
}
