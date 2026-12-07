using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Validates and normalizes A2UI message dictionaries across protocol versions (v0.8, v0.9, v0.9.1, v1.0).
/// </summary>
public static class MessageHelpers
{
    private static readonly HashSet<string> V08MessageKeys =
        ["beginRendering", "surfaceUpdate", "dataModelUpdate", "deleteSurface"];

    private static readonly HashSet<string> V09MessageKeys =
        ["createSurface", "updateComponents", "updateDataModel", "deleteSurface"];

    private static readonly HashSet<string> V10MessageKeys =
        ["createSurface", "updateComponents", "updateDataModel", "deleteSurface", "callRendererFunction"];

    /// <summary>
    /// Validates and clones raw message dictionaries into canonical message models.
    /// </summary>
    public static List<JsonObject> ToMessageModels(IEnumerable<JsonObject> messages)
    {
        var result = new List<JsonObject>();
        foreach (var msg in messages)
        {
            ValidateMessageEnvelope(msg);
            result.Add((JsonObject)msg.DeepClone());
        }
        return result;
    }

    /// <summary>
    /// Deep-clones a sequence of message objects into a new list.
    /// </summary>
    public static List<JsonObject> ToMessageDicts(IEnumerable<JsonObject> messages)
    {
        return messages.Select(m => (JsonObject)m.DeepClone()).ToList();
    }

    /// <summary>
    /// Normalizes a prompt example into a flat list of message dictionaries.
    /// </summary>
    public static List<JsonObject> NormalizePromptExampleMessages(JsonNode? raw)
    {
        List<JsonNode?> items;
        if (raw is JsonObject obj)
        {
            if (obj["messages"] is JsonArray msgsArr)
                items = msgsArr.ToList();
            else
                items = [obj];
        }
        else if (raw is JsonArray arr)
        {
            items = arr.ToList();
        }
        else
        {
            throw new A2uiValidationError(
                $"Prompt example must be a dict or a list of message dicts, got {raw?.GetType().Name ?? "null"}");
        }

        var normalized = new List<JsonObject>();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is not JsonObject itemObj)
                throw new A2uiValidationError(
                    $"Prompt example item at index {i} must be a message dict, got {items[i]?.GetType().Name ?? "null"}");
            ValidateMessageEnvelope(itemObj);
            normalized.Add((JsonObject)itemObj.DeepClone());
        }
        return normalized;
    }

    /// <summary>
    /// Validates the outer envelope structure and required fields of an A2UI protocol message.
    /// </summary>
    public static void ValidateMessageEnvelope(JsonObject msg)
    {
        var versionStr = msg["version"]?.GetValue<string>();
        if (versionStr is not null)
        {
            if (A2uiVersionExtensions.TryToProtocolVersion(versionStr, out var ver))
            {
                if (ver == A2uiVersion.V10)
                {
                    ValidateV10Envelope(msg, versionStr);
                    return;
                }
                if (ver is A2uiVersion.V09 or A2uiVersion.V091)
                {
                    ValidateV09Envelope(msg, versionStr);
                    return;
                }
            }
            throw new A2uiValidationError($"Unsupported protocol version '{versionStr}' in message envelope.");
        }

        // v0.8 messages have no "version" property
        int actionCount = 0;
        string? actionKey = null;
        foreach (var kvp in msg)
        {
            if (!V08MessageKeys.Contains(kvp.Key))
                throw new A2uiValidationError($"Unknown property '{kvp.Key}' in v0.8 message envelope.");
            actionCount++;
            actionKey = kvp.Key;
        }
        if (actionCount != 1 || actionKey is null || msg[actionKey] is not JsonObject payload)
            throw new A2uiValidationError("v0.8 message must contain exactly one valid operation object.");

        if (payload["surfaceId"] is not JsonValue sidVal || !sidVal.TryGetValue<string>(out _))
            throw new A2uiValidationError($"v0.8 '{actionKey}' requires a string 'surfaceId'.");

        switch (actionKey)
        {
            case "beginRendering":
                if (payload["root"] is not JsonValue rVal || !rVal.TryGetValue<string>(out _))
                    throw new A2uiValidationError("v0.8 'beginRendering' requires a string 'root'.");
                break;
            case "surfaceUpdate":
                if (payload["components"] is not JsonArray comps || comps.Count == 0)
                    throw new A2uiValidationError("v0.8 'surfaceUpdate' requires a non-empty 'components' array.");
                foreach (var comp in comps)
                {
                    if (comp is not JsonObject compObj ||
                        compObj["id"] is not JsonValue idVal || !idVal.TryGetValue<string>(out _) ||
                        compObj["component"] is not JsonObject)
                    {
                        throw new A2uiValidationError("v0.8 component must have string 'id' and object 'component'.");
                    }
                }
                break;
            case "dataModelUpdate":
                if (payload["contents"] is not JsonArray)
                    throw new A2uiValidationError("v0.8 'dataModelUpdate' requires a 'contents' array.");
                break;
        }
    }

    private static void ValidateV09Envelope(JsonObject msg, string versionStr)
    {
        if (versionStr is not ("v0.9" or "v0.9.1"))
            throw new A2uiValidationError($"Invalid v0.9 version string '{versionStr}'.");

        string? actionKey = null;
        foreach (var kvp in msg)
        {
            if (kvp.Key == "version") continue;
            if (!V09MessageKeys.Contains(kvp.Key) || actionKey is not null)
                throw new A2uiValidationError($"Invalid v0.9 message key '{kvp.Key}'.");
            actionKey = kvp.Key;
        }
        if (actionKey is null || msg[actionKey] is not JsonObject payload)
            throw new A2uiValidationError("v0.9 message must have exactly one operation payload.");

        if (payload["surfaceId"] is not JsonValue sidVal || !sidVal.TryGetValue<string>(out _))
            throw new A2uiValidationError($"v0.9 '{actionKey}' requires a string 'surfaceId'.");

        switch (actionKey)
        {
            case "createSurface":
                if (payload["catalogId"] is not JsonValue cidVal || !cidVal.TryGetValue<string>(out _))
                    throw new A2uiValidationError("v0.9 'createSurface' requires a string 'catalogId'.");
                foreach (var k in payload.Select(p => p.Key))
                {
                    if (k is not ("surfaceId" or "catalogId" or "theme" or "sendDataModel"))
                        throw new A2uiValidationError($"Unknown property '{k}' in v0.9 'createSurface'.");
                }
                break;
            case "updateComponents":
                if (payload["components"] is not JsonArray comps || comps.Count == 0)
                    throw new A2uiValidationError("v0.9 'updateComponents' requires a non-empty 'components' array.");
                foreach (var comp in comps)
                {
                    if (comp is not JsonObject compObj ||
                        compObj["id"] is not JsonValue idVal || !idVal.TryGetValue<string>(out _) ||
                        compObj["component"] is not JsonValue cVal || !cVal.TryGetValue<string>(out _))
                    {
                        throw new A2uiValidationError("v0.9 component must have string 'id' and string 'component'.");
                    }
                }
                break;
            case "updateDataModel":
                foreach (var k in payload.Select(p => p.Key))
                {
                    if (k is not ("surfaceId" or "path" or "value"))
                        throw new A2uiValidationError($"Unknown property '{k}' in v0.9 'updateDataModel'.");
                }
                break;
            case "deleteSurface":
                foreach (var k in payload.Select(p => p.Key))
                {
                    if (k != "surfaceId")
                        throw new A2uiValidationError($"Unknown property '{k}' in v0.9 'deleteSurface'.");
                }
                break;
        }
    }

    private static void ValidateV10Envelope(JsonObject msg, string versionStr)
    {
        if (versionStr is not ("1.0" or "v1.0"))
            throw new A2uiValidationError($"Invalid v1.0 version string '{versionStr}'.");

        string? actionKey = null;
        foreach (var kvp in msg)
        {
            if (kvp.Key == "version") continue;
            if (!V10MessageKeys.Contains(kvp.Key) || actionKey is not null)
                throw new A2uiValidationError($"Invalid v1.0 message key '{kvp.Key}'.");
            actionKey = kvp.Key;
        }
        if (actionKey is null || msg[actionKey] is not JsonObject payload)
            throw new A2uiValidationError("v1.0 message must have exactly one operation payload.");

        if (actionKey == "callRendererFunction")
        {
            if (payload["functionCallId"] is not JsonValue fcid || !fcid.TryGetValue<string>(out var fcidStr) || string.IsNullOrEmpty(fcidStr))
                throw new A2uiValidationError("v1.0 'callRendererFunction' requires a non-empty string 'functionCallId'.");
            if (payload["callFunction"] is not JsonObject cfObj ||
                cfObj["@call"] is not JsonValue callVal || !callVal.TryGetValue<string>(out _))
            {
                throw new A2uiValidationError("v1.0 'callRendererFunction' requires a valid 'callFunction' with '@call'.");
            }
            return;
        }

        if (payload["surfaceId"] is not JsonValue sidVal || !sidVal.TryGetValue<string>(out _))
            throw new A2uiValidationError($"v1.0 '{actionKey}' requires a string 'surfaceId'.");

        switch (actionKey)
        {
            case "createSurface":
                foreach (var k in payload.Select(p => p.Key))
                {
                    if (k is not ("surfaceId" or "catalogId" or "theme" or "sendDataModel" or "components" or "dataModel" or "metadata"))
                        throw new A2uiValidationError($"Unknown property '{k}' in v1.0 'createSurface'.");
                }
                if (payload["components"] is JsonArray inlineComps)
                {
                    if (inlineComps.Count == 0)
                        throw new A2uiValidationError("v1.0 'createSurface.components' must not be empty when present.");
                    ValidateV10ComponentsArray(inlineComps);
                }
                else if (payload.ContainsKey("components") && payload["components"] is not null)
                {
                    throw new A2uiValidationError("v1.0 'createSurface.components' must be an array.");
                }
                break;
            case "updateComponents":
                if (payload["components"] is not JsonArray comps || comps.Count == 0)
                    throw new A2uiValidationError("v1.0 'updateComponents' requires a non-empty 'components' array.");
                ValidateV10ComponentsArray(comps);
                break;
            case "updateDataModel":
                foreach (var k in payload.Select(p => p.Key))
                {
                    if (k is not ("surfaceId" or "path" or "value" or "metadata"))
                        throw new A2uiValidationError($"Unknown property '{k}' in v1.0 'updateDataModel'.");
                }
                break;
            case "deleteSurface":
                foreach (var k in payload.Select(p => p.Key))
                {
                    if (k != "surfaceId")
                        throw new A2uiValidationError($"Unknown property '{k}' in v1.0 'deleteSurface'.");
                }
                break;
        }
    }

    private static void ValidateV10ComponentsArray(JsonArray comps)
    {
        foreach (var comp in comps)
        {
            if (comp is not JsonObject compObj ||
                compObj["id"] is not JsonValue idVal || !idVal.TryGetValue<string>(out _) ||
                compObj["component"] is not JsonValue cVal || !cVal.TryGetValue<string>(out _))
            {
                throw new A2uiValidationError("v1.0 component must have string 'id' and string 'component'.");
            }
        }
    }
}
