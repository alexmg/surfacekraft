using System.Text.Json;
using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.Parser;

/// <summary>
/// Parses a complete LLM response for one inference format.
/// </summary>
public abstract class FormatParser
{
    public virtual IReadOnlyList<A2uiCatalog> Catalogs => [];
    public virtual bool SupportsStreaming => true;

    public abstract bool HasA2ui(string content);

    public virtual bool HasFormatContent(string content, bool complete = false) =>
        HasA2ui(content);

    public virtual IReadOnlyList<RawResponsePart> Unwrap(string content) =>
        string.IsNullOrEmpty(content)
            ? []
            : [new RawResponsePart(new TextPart(content), IsFinal: true)];

    public virtual string Wrap(IEnumerable<RawResponsePart> blocks)
    {
        var pieces = new List<string>();
        foreach (var block in blocks)
        {
            if (block.Part is TextPart tp)
            {
                pieces.Add(tp.Text);
            }
            else if (block.Part is RawA2uiPart rp)
            {
                pieces.Add(rp.A2uiRaw);
            }
        }
        return string.Join("\n", pieces);
    }

    public virtual List<JsonObject> Compile(string formatContent, bool isFinal = true) =>
        throw new NotSupportedException($"{GetType().Name} does not support direct block compilation.");

    public virtual string Decompile(IEnumerable<JsonObject> payload) =>
        throw new NotSupportedException($"{GetType().Name} does not support decompilation.");

    /// <summary>
    /// Extracts A2UI blocks from <paramref name="content"/> without catalog or topology checks.
    /// </summary>
    public abstract IReadOnlyList<ResponsePart> Extract(string content);

    /// <summary>
    /// Parses <paramref name="content"/> into <see cref="TextPart"/> and <see cref="A2uiPart"/> items,
    /// validating against <paramref name="state"/> (or a fresh <see cref="RendererState"/>).
    /// </summary>
    public abstract IReadOnlyList<ResponsePart> Parse(string content, RendererState? state = null);

    public virtual IReadOnlyList<ResponsePart> ParseResponse(
        string content,
        bool wrapped = true,
        RendererState? state = null) =>
        Parse(content, state);

    protected virtual (List<JsonObject> Messages, IReadOnlyList<string> Touched) ApplyBlock(
        string formatContent,
        bool isFinal,
        RendererState state)
    {
        List<JsonObject> messages;
        try
        {
            messages = Compile(formatContent, isFinal: isFinal);
        }
        catch (A2uiError)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new A2uiCompilationError(
                $"Failed to compile A2UI block: {ex.Message}",
                rawContent: formatContent,
                innerException: ex);
        }

        var touched = state.Apply(messages);
        return (MessageHelpers.ToMessageModels(messages), touched);
    }

    protected IReadOnlyList<ResponsePart> ParseResponseWithUnwrap(
        string content,
        bool wrapped,
        RendererState? state)
    {
        var target = state ?? new RendererState(Catalogs);
        var responseParts = new List<ResponsePart>();
        var touched = new Dictionary<string, bool>(StringComparer.Ordinal);
        var incomplete = new HashSet<string>(StringComparer.Ordinal);

        target.RunInTransaction(() =>
        {
            try
            {
                var rawParts = wrapped
                    ? Unwrap(content)
                    : [new RawResponsePart(new RawA2uiPart(content), IsFinal: true)];

                foreach (var rawPart in rawParts)
                {
                    if (rawPart.Part is TextPart tp)
                    {
                        responseParts.Add(tp);
                    }
                    else if (rawPart.Part is RawA2uiPart rp)
                    {
                        var (messages, blockTouched) = ApplyBlock(rp.A2uiRaw, rawPart.IsFinal, target);
                        responseParts.Add(new A2uiPart(messages));
                        foreach (var sid in blockTouched)
                        {
                            touched[sid] = true;
                            if (!rawPart.IsFinal)
                                incomplete.Add(sid);
                        }
                    }
                }
            }
            catch (A2uiError ex)
            {
                ex.PartialResults = responseParts.Cast<object>().ToList();
                throw;
            }

            try
            {
                var complete = touched.Keys.Where(s => !incomplete.Contains(s)).ToList();
                if (complete.Count > 0)
                    target.CheckTopology(complete);
            }
            catch (A2uiError ex)
            {
                ex.PartialResults = responseParts.Where(p => p is TextPart).Cast<object>().ToList();
                throw;
            }

            target.MarkChecked(incomplete);
        });

        return responseParts;
    }

    public abstract ResponseStream OpenStream(
        bool wrapped = true,
        RendererState? state = null,
        string afterRejectedBlock = "end");

    public IReadOnlyList<JsonObject> ParseToMessages(string content, RendererState? state = null)
    {
        var messages = new List<JsonObject>();
        foreach (var part in Parse(content, state))
        {
            if (part is A2uiPart a2uiPart)
            {
                messages.AddRange(a2uiPart.A2ui);
            }
        }

        return messages;
    }
}

/// <summary>
/// Incrementally parses a chunked LLM response for one inference format.
/// </summary>
public abstract class ResponseStream
{
    public virtual RendererState? State => null;
    public virtual bool IsInBlock => false;

    public abstract IReadOnlyList<StreamPart> Append(string chunk);
    public abstract IReadOnlyList<StreamPart> FinalizeStream();

    public virtual IReadOnlyList<StreamPart> Feed(string chunk) => Append(chunk);
    public virtual IReadOnlyList<StreamPart> Close() => FinalizeStream();
}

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
