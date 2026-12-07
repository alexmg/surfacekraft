using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Streaming parser implementation for A2UI v0.8 specification.
/// </summary>
internal sealed class A2uiStreamParserV08 : A2uiStreamParser
{
    private readonly HashSet<string> _yieldedBeginRenderingSurfaces = new(StringComparer.Ordinal);

    public A2uiStreamParserV08(A2uiCatalog? catalog) : base(catalog) { }

    protected override JsonObject PlaceholderComponent => new()
    {
        ["component"] = new JsonObject
        {
            ["Row"] = new JsonObject
            {
                ["children"] = new JsonObject
                {
                    ["explicitList"] = new JsonArray(),
                },
            },
        },
    };

    protected override string DataModelMsgType => "dataModelUpdate";

    protected override HashSet<string> YieldedSurfacesSet => _yieldedBeginRenderingSurfaces;

    protected override bool IsProtocolMsg(JsonObject obj) =>
        obj.ContainsKey("beginRendering") ||
        obj.ContainsKey("surfaceUpdate") ||
        obj.ContainsKey("dataModelUpdate") ||
        obj.ContainsKey("deleteSurface");

    protected override void SniffMetadata()
    {
        string? GetLatestValue(string key)
        {
            var buf = JsonBuffer;
            var idx = buf.Length;
            while (true)
            {
                idx = buf.LastIndexOf($"\"{key}\"", idx - 1, StringComparison.Ordinal);
                if (idx < 0) return null;
                var m = Regex.Match(buf[idx..], $@"""{Regex.Escape(key)}""\s*:\s*""([^""]+)""");
                if (m.Success) return m.Groups[1].Value;
                if (idx == 0) return null;
            }
        }

        var sid = GetLatestValue("surfaceId");
        if (sid is not null) SurfaceId = sid;

        var root = GetLatestValue("root");
        if (root is not null) RootId = root;

        if (JsonBuffer.Contains("\"beginRendering\":", StringComparison.Ordinal)) AddMsgType("beginRendering");
        if (JsonBuffer.Contains("\"surfaceUpdate\":", StringComparison.Ordinal)) AddMsgType("surfaceUpdate");
        if (JsonBuffer.Contains("\"dataModelUpdate\":", StringComparison.Ordinal)) AddMsgType("dataModelUpdate");
        if (JsonBuffer.Contains("\"deleteSurface\":", StringComparison.Ordinal)) AddMsgType("deleteSurface");
    }

    protected override bool HandleCompleteObject(JsonObject obj, string? sid, List<ResponsePart> messages)
    {
        if (Validator is not null)
        {
            try { Validator.Validate(obj, rootId: sid, ValidationConfig.Relaxed); }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException($"Validation failed: {ex.Message}", ex);
            }
        }

        // Determine surface id
        var surfaceId = obj["surfaceId"]?.GetValue<string>() ?? SurfaceId;
        if (obj["surfaceUpdate"] is JsonObject su)
            surfaceId = su["surfaceId"]?.GetValue<string>() ?? surfaceId;
        else if (obj["beginRendering"] is JsonObject br2)
            surfaceId = br2["surfaceId"]?.GetValue<string>() ?? surfaceId;
        else if (obj["deleteSurface"] is JsonObject ds)
            surfaceId = ds["surfaceId"]?.GetValue<string>() ?? (obj["deleteSurface"] as JsonValue)?.GetValue<string>() ?? surfaceId;

        SurfaceId = surfaceId;
        sid = SurfaceId ?? "unknown";

        if (obj.ContainsKey("deleteSurface"))
        {
            if (YieldedSurfacesSet.Contains(sid) || BufferedStartMessage is not null)
                DeleteSurface(sid);
        }

        if (IsDeleted(sid)) return true;

        // Buffer surface updates that arrive before beginRendering
        if ((obj.ContainsKey("surfaceUpdate") || obj.ContainsKey("deleteSurface")) &&
            !YieldedSurfacesSet.Contains(sid) && BufferedStartMessage is null)
        {
            if (!PendingMessages.ContainsKey(sid)) PendingMessages[sid] = [];
            PendingMessages[sid].Add(obj);
            return true;
        }

        if (obj["beginRendering"] is JsonObject br)
        {
            SurfaceId = br["surfaceId"]?.GetValue<string>() ?? SurfaceId;
            RootId = br["root"]?.GetValue<string>() ?? RootId ?? "root";
            BufferedStartMessage = obj;

            if (!YieldedStartMessages.Contains(sid))
            {
                YieldMessages([obj], messages);
                YieldedStartMessages.Add(sid);
                YieldedSurfacesSet.Add(sid);
                BufferedStartMessage = null;
            }

            if (PendingMessages.TryGetValue(sid, out var pending))
            {
                PendingMessages.Remove(sid);
                foreach (var pm in pending)
                    HandleCompleteObject(pm, sid, messages);
            }

            YieldReachable(messages);
            return true;
        }

        if (obj["surfaceUpdate"] is JsonObject suBody)
        {
            AddMsgType("surfaceUpdate");
            var components = suBody["components"] as JsonArray ?? new JsonArray();
            foreach (var comp in components.OfType<JsonObject>())
            {
                if (comp["id"]?.GetValue<string>() is { } compId)
                    SeenComponents[compId] = comp;
            }

            YieldReachable(messages, checkRoot: true, raiseOnOrphans: false);
            return true;
        }

        if (obj["dataModelUpdate"] is JsonObject dmBody)
        {
            AddMsgType("dataModelUpdate");
            UpdateDataModel(dmBody, messages);
            YieldMessages([obj], messages);
            YieldReachable(messages, checkRoot: false, raiseOnOrphans: false);
            return true;
        }

        if (obj.ContainsKey("deleteSurface"))
        {
            YieldMessages([obj], messages);
            return true;
        }

        YieldMessages([obj], messages);
        return true;
    }

    protected override JsonObject ConstructPartialMessage(List<JsonObject> processedComponents, string activeMsgType)
    {
        var payload = new JsonObject
        {
            ["surfaceId"] = SurfaceId,
            ["components"] = BuildComponentsArray(processedComponents),
        };
        return new JsonObject { ["surfaceUpdate"] = payload };
    }

    protected override string? GetActiveMsgTypeForComponents()
    {
        if (ActiveMsgType is not null) return ActiveMsgType;
        foreach (var mt in MsgTypes)
        {
            if (mt is "surfaceUpdate" or "beginRendering")
            {
                ActiveMsgType = mt;
                return mt;
            }
        }

        return MsgTypes.Count > 0 ? MsgTypes[0] : null;
    }

    protected override void SniffPartialDataModel(List<ResponsePart> messages)
    {
        var msgType = DataModelMsgType;
        if (!JsonBuffer.Contains($"\"{msgType}\"", StringComparison.Ordinal)) return;

        for (var i = 0; i < JsonBuffer.Length; i++)
        {
            // Walk through brace stack entries (innermost first)
        }

        // Look through brace stack entries
        var bufRef = JsonBuffer;
        TrySniffDataModelFromBuffer(bufRef, msgType, messages);
    }

    private void TrySniffDataModelFromBuffer(string buf, string msgType, List<ResponsePart> messages)
    {
        // Try to parse from various start positions in the buffer
        var searchStr = $"\"{msgType}\"";
        var pos = buf.IndexOf(searchStr, StringComparison.Ordinal);
        if (pos < 0) return;

        // Find the enclosing { by scanning backwards
        var braceStart = buf.LastIndexOf('{', pos);
        if (braceStart < 0) return;

        var rawFragment = buf[braceStart..];
        TryParseAndSniffDataModel(rawFragment, msgType, messages);
    }

    private void TryParseAndSniffDataModel(string rawFragment, string msgType, List<ResponsePart> messages)
    {
        JsonObject? obj = null;
        var fixedFragment = FixJson(rawFragment);
        if (!string.IsNullOrEmpty(fixedFragment))
        {
            try { obj = JsonNode.Parse(fixedFragment) as JsonObject; }
            catch (Exception) { }
        }

        if (obj is null)
        {
            // Fallback: strip trailing commas
            var trimmed = rawFragment;
            while (trimmed.Contains(','))
            {
                var lastComma = trimmed.LastIndexOf(',');
                trimmed = trimmed[..lastComma];
                var fixedTrimmed = FixJson(trimmed);
                if (!string.IsNullOrEmpty(fixedTrimmed))
                {
                    try { obj = JsonNode.Parse(fixedTrimmed) as JsonObject; if (obj is not null) break; }
                    catch { }
                }
            }
        }

        if (obj is null || !obj.ContainsKey(msgType)) return;

        var dmObj = obj[msgType] as JsonObject;
        if (dmObj is null || dmObj["contents"] is null) return;

        var rawContents = dmObj["contents"];
        var contentsDict = ParseContentsToDict(rawContents);

        if (contentsDict.Count == 0) return;

        var delta = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var kv in contentsDict)
        {
            if (!ContentEquals(YieldedDataModel.GetValueOrDefault(kv.Key), kv.Value))
                delta[kv.Key] = kv.Value;
        }

        if (delta.Count == 0) return;

        var sidForDm = dmObj["surfaceId"]?.GetValue<string>() ?? SurfaceId ?? "default";

        // Build delta contents list from the raw contents, keeping only valid entries
        List<JsonObject>? deltaContents = null;
        if (rawContents is JsonArray contentsArr)
        {
            var rawList = contentsArr.OfType<JsonObject>().ToList();
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            var deltaList = new List<JsonObject>();
            for (var i = rawList.Count - 1; i >= 0; i--)
            {
                var entry = rawList[i];
                var k = entry["key"]?.GetValue<string>();
                if (k is not null && contentsDict.ContainsKey(k) && seenKeys.Add(k))
                    deltaList.Insert(0, entry);
            }

            deltaContents = PruneIncompleteDataModelEntries(deltaList);
        }

        if (deltaContents is null || deltaContents.Count == 0) return;

        var deltaPayload = new JsonObject { ["surfaceId"] = sidForDm };
        var contentsNode = new JsonArray();
        foreach (var dc in deltaContents) contentsNode.Add((JsonNode)dc.DeepClone());
        deltaPayload["contents"] = contentsNode;

        if (dmObj["path"] is not null) deltaPayload["path"] = dmObj["path"]?.DeepClone();

        var deltaMsg = new JsonObject { [msgType] = deltaPayload };
        YieldMessages([deltaMsg], messages, strictIntegrity: false);

        foreach (var kv in contentsDict)
            YieldedDataModel[kv.Key] = kv.Value;

        UpdateDataModel(dmObj, messages);
    }

    private static bool ContentEquals(object? a, object? b)
    {
        if (a is null && b is null) return true;
        if (a is null || b is null) return false;
        if (a is JsonNode na && b is JsonNode nb)
            return JsonNode.DeepEquals(na, nb);
        return a.Equals(b);
    }

    protected override bool DeduplicateDataModel(JsonObject m, bool strictIntegrity)
    {
        if (!m.ContainsKey("dataModelUpdate")) return true;

        var dm = m["dataModelUpdate"] as JsonObject;
        var rawContents = dm?["contents"];
        var contentsDict = ParseContentsToDict(rawContents);

        if (contentsDict.Count == 0) return true;

        var isNew = false;
        foreach (var kv in contentsDict)
        {
            if (!ContentEquals(YieldedDataModel.GetValueOrDefault(kv.Key), kv.Value))
            {
                isNew = true;
                break;
            }
        }

        if (!isNew && strictIntegrity) return false;

        foreach (var kv in contentsDict)
            YieldedDataModel[kv.Key] = kv.Value;

        return true;
    }

    private static JsonArray BuildComponentsArray(IEnumerable<JsonObject> components)
    {
        var arr = new JsonArray();
        foreach (var c in components) arr.Add((JsonNode)c.DeepClone());
        return arr;
    }
}
