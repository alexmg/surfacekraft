using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.A2a;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Multi-rail sub-agent ownership map coordinating A2UI surfaces (via <see cref="A2uiSubagentMap"/>),
/// Open Intelligent UI widgets, and MCP App instances without cross-subagent ID collisions.
/// </summary>
public static class SurfacekraftSubagentMap
{
    /// <summary>State dictionary key prefix for Intelligent UI widget ownership.</summary>
    public const string WidgetKeyPrefix = "iui_widget_id_";

    /// <summary>State dictionary key prefix for MCP App instance ownership.</summary>
    public const string McpAppKeyPrefix = "mcp_app_id_";

    /// <summary>Returns the state dictionary key for an Intelligent UI widget ID.</summary>
    public static string GetWidgetKey(string widgetId) => WidgetKeyPrefix + widgetId;

    /// <summary>Returns the state dictionary key for an MCP App instance ID.</summary>
    public static string GetMcpAppKey(string appId) => McpAppKeyPrefix + appId;

    /// <summary>Registers <paramref name="author"/> as the owner of <paramref name="widgetId"/>, throwing <see cref="SurfaceIdAlreadyExistsError"/> on cross-subagent collision.</summary>
    public static IReadOnlyDictionary<string, string?> RegisterWidgetOwner(
        string widgetId,
        string author,
        IDictionary<string, object?> state)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(widgetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(author);
        ArgumentNullException.ThrowIfNull(state);

        return ClaimOwner(GetWidgetKey(widgetId.Trim()), widgetId.Trim(), author.Trim(), state, "Widget");
    }

    /// <summary>Registers <paramref name="author"/> as the owner of <paramref name="appId"/>, throwing <see cref="SurfaceIdAlreadyExistsError"/> on cross-subagent collision.</summary>
    public static IReadOnlyDictionary<string, string?> RegisterMcpAppOwner(
        string appId,
        string author,
        IDictionary<string, object?> state)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        ArgumentException.ThrowIfNullOrWhiteSpace(author);
        ArgumentNullException.ThrowIfNull(state);

        return ClaimOwner(GetMcpAppKey(appId.Trim()), appId.Trim(), author.Trim(), state, "MCP App");
    }

    /// <summary>Looks up the owning sub-agent for an Intelligent UI <paramref name="widgetId"/>.</summary>
    public static string? GetWidgetOwner(string widgetId, IDictionary<string, object?> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return !string.IsNullOrWhiteSpace(widgetId) &&
               state.TryGetValue(GetWidgetKey(widgetId.Trim()), out var val) &&
               val is string owner
            ? owner
            : null;
    }

    /// <summary>Looks up the owning sub-agent for an MCP App <paramref name="appId"/>.</summary>
    public static string? GetMcpAppOwner(string appId, IDictionary<string, object?> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return !string.IsNullOrWhiteSpace(appId) &&
               state.TryGetValue(GetMcpAppKey(appId.Trim()), out var val) &&
               val is string owner
            ? owner
            : null;
    }

    /// <summary>Resolves the owning sub-agent for an incoming <see cref="IntelligentUiDataPart"/>.</summary>
    public static string? GetSubagentNameForWidgetPart(
        IntelligentUiDataPart? part,
        IDictionary<string, object?> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (part is null || !IntelligentUiA2a.IsIntelligentUiPart(part))
        {
            return null;
        }

        if (part.Metadata.TryGetValue(IntelligentUiA2a.WidgetIdKey, out var metaId) &&
            metaId is string id &&
            !string.IsNullOrWhiteSpace(id))
        {
            return GetWidgetOwner(id, state);
        }

        if (part.Data is JsonObject obj &&
            obj["widgetId"] is JsonValue val &&
            val.TryGetValue<string>(out var bodyId) &&
            !string.IsNullOrWhiteSpace(bodyId))
        {
            return GetWidgetOwner(bodyId, state);
        }

        return null;
    }

    /// <summary>Resolves the owning sub-agent for an incoming <see cref="McpAppDataPart"/>.</summary>
    public static string? GetSubagentNameForMcpAppPart(
        McpAppDataPart? part,
        IDictionary<string, object?> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (part is null || !McpAppsA2a.IsMcpAppPart(part))
        {
            return null;
        }

        if (part.Metadata.TryGetValue(McpAppsA2a.AppIdKey, out var metaId) &&
            metaId is string id &&
            !string.IsNullOrWhiteSpace(id))
        {
            return GetMcpAppOwner(id, state);
        }

        if (part.Data is JsonObject obj &&
            obj["appId"] is JsonValue val &&
            val.TryGetValue<string>(out var bodyId) &&
            !string.IsNullOrWhiteSpace(bodyId))
        {
            return GetMcpAppOwner(bodyId, state);
        }

        return null;
    }

    /// <summary>Delegates A2UI surface ownership updates to <see cref="A2uiSubagentMap.UpdateFromServerEvent"/>.</summary>
    public static IReadOnlyDictionary<string, string?> UpdateA2uiSurfaceOwner(
        JsonObject? messageData,
        string author,
        IDictionary<string, object?> state) =>
        A2uiSubagentMap.UpdateFromServerEvent(messageData, author, state);

    private static IReadOnlyDictionary<string, string?> ClaimOwner(
        string key,
        string id,
        string author,
        IDictionary<string, object?> state,
        string kind)
    {
        if (state.TryGetValue(key, out var existingObj) &&
            existingObj is string existingOwner &&
            !string.IsNullOrEmpty(existingOwner) &&
            !string.Equals(existingOwner, author, StringComparison.Ordinal))
        {
            throw new SurfaceIdAlreadyExistsError(
                id,
                $"{kind} ID {id} already exists: previously created by {existingOwner}, and {author} tried to claim it");
        }

        state[key] = author;
        return new Dictionary<string, string?>(StringComparer.Ordinal) { [key] = author };
    }
}
