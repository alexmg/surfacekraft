using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>Manages routing of tasks to sub-agents based on A2UI surface ownership.</summary>
public static class A2uiSubagentMap
{
    /// <summary>State dictionary key prefix used to record surface-to-subagent ownership.</summary>
    public const string KeyPrefix = "a2ui_surface_id_";

    /// <summary>Returns the state dictionary key for <paramref name="surfaceId"/>.</summary>
    public static string GetKey(string surfaceId) => KeyPrefix + surfaceId;

    /// <summary>Looks up the owning sub-agent name for <paramref name="surfaceId"/> in <paramref name="state"/>.</summary>
    public static string? GetSubagentName(string surfaceId, IDictionary<string, object?> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.TryGetValue(GetKey(surfaceId), out var value) && value is string subagentName)
        {
            return subagentName;
        }

        return null;
    }

    /// <summary>Looks up the owning sub-agent name for <paramref name="surfaceId"/> in a JSON <paramref name="state"/> object.</summary>
    public static string? GetSubagentName(string surfaceId, JsonObject state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.TryGetPropertyValue(GetKey(surfaceId), out var node) &&
            node is JsonValue val &&
            val.TryGetValue<string>(out var subagentName))
        {
            return subagentName;
        }

        return null;
    }

    /// <summary>Resolves the owning sub-agent name for an incoming client A2UI action or error <paramref name="a2aPart"/>.</summary>
    public static string? GetSubagentNameForClientEvent(A2uiDataPart? a2aPart, IDictionary<string, object?> state)
    {
        if (a2aPart is null || !A2uiA2a.IsA2uiPart(a2aPart) || a2aPart.Data is not JsonObject data)
        {
            return null;
        }

        string? surfaceId = null;
        if (data["action"] is JsonObject action && action["surfaceId"] is JsonValue actionSid && actionSid.TryGetValue<string>(out var s1))
        {
            surfaceId = s1;
        }
        else if (data["error"] is JsonObject error && error["surfaceId"] is JsonValue errorSid && errorSid.TryGetValue<string>(out var s2))
        {
            surfaceId = s2;
        }

        return !string.IsNullOrEmpty(surfaceId) ? GetSubagentName(surfaceId, state) : null;
    }

    /// <summary>
    /// Updates surface ownership in <paramref name="state"/> from a server <c>createSurface</c>, <c>beginRendering</c>,
    /// or <c>deleteSurface</c> message, returning the delta applied.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> UpdateFromServerEvent(
        JsonObject? messageData,
        string author,
        IDictionary<string, object?> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (messageData is null)
        {
            return new Dictionary<string, string?>(StringComparer.Ordinal);
        }

        var surfaceDict = messageData["createSurface"] as JsonObject ?? messageData["beginRendering"] as JsonObject;
        if (surfaceDict is not null &&
            surfaceDict["surfaceId"] is JsonValue sidVal &&
            sidVal.TryGetValue<string>(out var surfaceId) &&
            !string.IsNullOrEmpty(surfaceId))
        {
            var key = GetKey(surfaceId);
            if (state.TryGetValue(key, out var existingObj) && existingObj is string existingOwner && !string.IsNullOrEmpty(existingOwner))
            {
                throw new SurfaceIdAlreadyExistsError(
                    surfaceId,
                    $"Surface ID {surfaceId} already exists: surface was previously created by {existingOwner}, and {author} tried to create it again");
            }

            state[key] = author;
            return new Dictionary<string, string?>(StringComparer.Ordinal) { [key] = author };
        }

        if (messageData["deleteSurface"] is JsonObject deleteSurface &&
            deleteSurface["surfaceId"] is JsonValue delSidVal &&
            delSidVal.TryGetValue<string>(out var delSurfaceId) &&
            !string.IsNullOrEmpty(delSurfaceId))
        {
            var key = GetKey(delSurfaceId);
            if (state.ContainsKey(key))
            {
                state.Remove(key);
                return new Dictionary<string, string?>(StringComparer.Ordinal) { [key] = null };
            }
        }

        return new Dictionary<string, string?>(StringComparer.Ordinal);
    }

    /// <summary>
    /// Removes surfaces from <paramref name="clientDataModel"/> that are not owned by <paramref name="subagentName"/>.
    /// </summary>
    public static void StripUnownedSurfacesFromDataModel(
        string? subagentName,
        JsonObject clientDataModel,
        IDictionary<string, object?> state)
    {
        ArgumentNullException.ThrowIfNull(clientDataModel);
        ArgumentNullException.ThrowIfNull(state);

        if (clientDataModel[A2uiConstants.A2uiClientDataModelSurfacesKey] is not JsonObject surfaces)
        {
            return;
        }

        if (surfaces.Count == 0)
        {
            return;
        }

        if (string.IsNullOrEmpty(subagentName))
        {
            surfaces.Clear();
            return;
        }

        var toRemove = surfaces
            .Select(kv => kv.Key)
            .Where(sid => !string.Equals(GetSubagentName(sid, state), subagentName, StringComparison.Ordinal))
            .ToList();

        foreach (var sid in toRemove)
        {
            surfaces.Remove(sid);
        }
    }
}
