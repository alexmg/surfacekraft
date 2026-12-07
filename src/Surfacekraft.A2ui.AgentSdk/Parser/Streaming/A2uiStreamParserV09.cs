using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Streaming parser implementation for A2UI v0.9 specification.
/// </summary>
internal sealed class A2uiStreamParserV09 : A2uiStreamParser
{
    private readonly HashSet<string> _yieldedCreateSurfaces = new(StringComparer.Ordinal);

    public A2uiStreamParserV09(A2uiCatalog? catalog, bool disableValidation = false) : base(catalog, disableValidation)
    {
        DefaultRootId = "root";
    }

    protected override JsonObject PlaceholderComponent => new()
    {
        ["component"] = "Row",
        ["children"] = new JsonArray(),
    };

    protected override string DataModelMsgType => "updateDataModel";

    protected override HashSet<string> YieldedSurfacesSet => _yieldedCreateSurfaces;

    protected override bool IsProtocolMsg(JsonObject obj) =>
        obj.ContainsKey("createSurface") ||
        obj.ContainsKey("updateComponents") ||
        obj.ContainsKey("updateDataModel") ||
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

        if (JsonBuffer.Contains("\"createSurface\":", StringComparison.Ordinal)) AddMsgType("createSurface");
        if (JsonBuffer.Contains("\"updateComponents\":", StringComparison.Ordinal)) AddMsgType("updateComponents");
        if (JsonBuffer.Contains("\"updateDataModel\":", StringComparison.Ordinal)) AddMsgType("updateDataModel");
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
        if (obj["updateComponents"] is JsonObject uc)
            surfaceId = uc["surfaceId"]?.GetValue<string>() ?? surfaceId;
        else if (obj["createSurface"] is JsonObject cs)
            surfaceId = cs["surfaceId"]?.GetValue<string>() ?? surfaceId;

        SurfaceId = surfaceId;
        sid = SurfaceId ?? "unknown";

        if (obj["createSurface"] is JsonObject csBody)
        {
            RootId = csBody["root"]?.GetValue<string>() ?? RootId ?? DefaultRootId ?? "root";
            BufferedStartMessage = obj;

            if (csBody["components"] is JsonArray inlineComponents)
            {
                if (!YieldedIds.ContainsKey(sid))
                {
                    YieldedIds[sid] = new HashSet<string>(StringComparer.Ordinal);
                }

                foreach (var comp in inlineComponents.OfType<JsonObject>())
                {
                    if (comp["id"]?.GetValue<string>() is { } compId)
                    {
                        SeenComponents[compId] = comp;
                        YieldedIds[sid].Add(compId);
                        RecordYieldedContent(sid, compId, comp);
                    }
                }

                TopologyDirty = false;
            }

            if (!YieldedStartMessages.Contains(sid))
            {
                YieldMessages([obj], messages);
                YieldedStartMessages.Add(sid);
                YieldedSurfacesSet.Add(sid);
                BufferedStartMessage = null;
            }

            // Clear pending messages (createSurface means fresh start)
            PendingMessages.Remove(sid);

            YieldReachable(messages);
            return true;
        }

        if (obj["updateComponents"] is JsonObject ucBody)
        {
            AddMsgType("updateComponents");
            RootId = ucBody["root"]?.GetValue<string>() ?? RootId ?? DefaultRootId ?? "root";
            var components = ucBody["components"] as JsonArray ?? new JsonArray();
            foreach (var comp in components.OfType<JsonObject>())
            {
                if (comp["id"]?.GetValue<string>() is { } compId)
                    SeenComponents[compId] = comp;
            }

            YieldReachable(messages, checkRoot: true, raiseOnOrphans: false);
            return true;
        }

        if (obj.ContainsKey("deleteSurface"))
        {
            if (!YieldedStartMessages.Contains(sid))
            {
                PendingMessages.TryGetValue(sid, out var pending);
                (pending ??= []).Add(obj);
                PendingMessages[sid] = pending;
                return true;
            }

            AddMsgType("deleteSurface");
            YieldMessages([obj], messages);
            return true;
        }

        if (obj["updateDataModel"] is JsonObject udmBody)
        {
            AddMsgType("updateDataModel");
            UpdateDataModel(udmBody, messages);
            YieldMessages([obj], messages);
            return true;
        }

        return false;
    }

    protected override JsonObject ConstructPartialMessage(List<JsonObject> processedComponents, string activeMsgType)
    {
        var payload = new JsonObject();
        if (SurfaceId is not null) payload["surfaceId"] = SurfaceId;
        var arr = new JsonArray();
        foreach (var c in processedComponents) arr.Add((JsonNode)c.DeepClone());
        payload["components"] = arr;
        return new JsonObject
        {
            ["version"] = CatalogVersion.WireValue(),
            ["updateComponents"] = payload,
        };
    }

    protected override string? GetActiveMsgTypeForComponents()
    {
        if (ActiveMsgType is not null) return ActiveMsgType;
        foreach (var mt in MsgTypes)
        {
            if (mt is "updateComponents" or "createSurface")
            {
                ActiveMsgType = mt;
                return mt;
            }
        }

        return MsgTypes.Count > 0 ? MsgTypes[0] : null;
    }

    protected override JsonObject ConstructSniffedDataModelMessage(string activeMsgType, JsonObject deltaPayload) =>
        new() { ["version"] = CatalogVersion.WireValue(), [activeMsgType] = deltaPayload };

    protected override void SniffPartialDataModel(List<ResponsePart> messages)
    {
        var msgType = DataModelMsgType;
        if (!JsonBuffer.Contains($"\"{msgType}\"", StringComparison.Ordinal)) return;

        var pos = JsonBuffer.IndexOf($"\"{msgType}\"", StringComparison.Ordinal);
        if (pos < 0) return;

        var braceStart = JsonBuffer.LastIndexOf('{', pos);
        if (braceStart < 0) return;

        var rawFragment = JsonBuffer[braceStart..];
        TrySniffV09DataModel(rawFragment, msgType, messages);
    }

    private void TrySniffV09DataModel(string rawFragment, string msgType, List<ResponsePart> messages)
    {
        JsonObject? obj = null;
        var fixedFragment = FixJson(rawFragment);
        if (!string.IsNullOrEmpty(fixedFragment))
        {
            try { obj = JsonNode.Parse(fixedFragment) as JsonObject; }
            catch { }
        }

        if (obj is null)
        {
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

        var udmObj = obj[msgType] as JsonObject;
        if (udmObj is null || udmObj["value"] is null) return;

        var valueMap = udmObj["value"] as JsonObject;
        if (valueMap is null) return;

        var delta = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var kv in valueMap)
        {
            if (!JsonNodeEquals(YieldedDataModel.GetValueOrDefault(kv.Key) as JsonNode, kv.Value))
                delta[kv.Key] = kv.Value;
        }

        if (delta.Count == 0) return;

        var sidForDm = udmObj["surfaceId"]?.GetValue<string>() ?? SurfaceId ?? "default";
        var deltaPayload = new JsonObject
        {
            ["surfaceId"] = sidForDm,
            ["value"] = BuildDeltaValueMap(delta),
        };

        var deltaMsg = ConstructSniffedDataModelMessage(msgType, deltaPayload);
        YieldMessages([deltaMsg], messages, strictIntegrity: false);

        foreach (var kv in delta)
            YieldedDataModel[kv.Key] = kv.Value;
    }

    private static JsonObject BuildDeltaValueMap(Dictionary<string, JsonNode?> delta)
    {
        var obj = new JsonObject();
        foreach (var kv in delta)
            obj[kv.Key] = kv.Value?.DeepClone();
        return obj;
    }

    protected override bool DeduplicateDataModel(JsonObject m, bool strictIntegrity)
    {
        if (!m.ContainsKey("updateDataModel")) return true;

        var udm = m["updateDataModel"] as JsonObject;
        if (udm is null) return true;

        var isNew = false;
        foreach (var kv in udm)
        {
            if (kv.Key is "surfaceId" or "root") continue;
            if (!JsonNodeEquals(YieldedDataModel.GetValueOrDefault(kv.Key) as JsonNode, kv.Value))
            {
                isNew = true;
                break;
            }
        }

        if (!isNew && strictIntegrity) return false;

        foreach (var kv in udm)
        {
            if (kv.Key is not ("surfaceId" or "root"))
                YieldedDataModel[kv.Key] = kv.Value;
        }

        return true;
    }

    private static bool JsonNodeEquals(JsonNode? a, JsonNode? b)
    {
        if (a is null && b is null) return true;
        if (a is null || b is null) return false;
        return JsonNode.DeepEquals(a, b);
    }
}
