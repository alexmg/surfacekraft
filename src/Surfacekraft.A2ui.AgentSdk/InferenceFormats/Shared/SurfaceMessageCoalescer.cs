using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;

/// <summary>
/// Coalesces consecutive surface messages (<c>createSurface</c>, <c>updateComponents</c>, <c>updateDataModel</c>)
/// for decompilers.
/// </summary>
public static class SurfaceMessageCoalescer
{
    /// <summary>
    /// Coalesces consecutive surface operations in <paramref name="messages"/> into higher-level
    /// <see cref="CoalescedMessage"/> entries suitable for decompilation.
    /// </summary>
    /// <param name="messages">The sequence of A2UI protocol messages to coalesce.</param>
    /// <param name="v1"><c>true</c> when processing A2UI v1.0+ messages; otherwise <c>false</c>.</param>
    /// <param name="defaultSurfaceCatalogId">Default catalog ID used when a surface does not specify one.</param>
    /// <param name="componentCatalogOverride">Optional callback returning a component-level catalog override.</param>
    /// <returns>The list of coalesced messages.</returns>
    public static List<CoalescedMessage> CoalesceSurfaceMessages(
        IEnumerable<JsonObject> messages,
        bool v1,
        string? defaultSurfaceCatalogId,
        Func<JsonObject, string?, string?>? componentCatalogOverride = null)
    {
        var coalesced = new List<CoalescedMessage>();
        var surfaceCatalog = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var rawMsg in messages)
        {
            var msg = NormalizeV08Message(rawMsg);

            if (msg["createSurface"] is JsonObject cs)
            {
                var sid = cs["surfaceId"]?.GetValue<string>() ?? "default";
                var catId = cs.ContainsKey("catalogId")
                    ? cs["catalogId"]?.GetValue<string>()
                    : defaultSurfaceCatalogId;
                var sendDm = cs["sendDataModel"] is JsonValue sdmVal && sdmVal.TryGetValue<bool>(out var b) ? (bool?)b : null;
                var comps = cs["components"] is JsonArray compArr
                    ? compArr.OfType<JsonObject>().Select(c => (JsonObject)c.DeepClone()).ToList()
                    : new List<JsonObject>();
                var dm = cs["dataModel"] is JsonObject dmObj
                    ? (JsonObject)dmObj.DeepClone()
                    : new JsonObject();
                var ext = ReadMetadataExtensions(cs);
                var compExts = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
                foreach (var c in comps)
                {
                    if (ReadComponentExtensions(c, v1) is { } ce && c["id"]?.GetValue<string>() is { } cid)
                        compExts[cid] = ce;
                }

                surfaceCatalog[sid] = catId;
                coalesced.Add(new CoalescedMessage(
                    Kind: "create",
                    SurfaceId: sid,
                    CatalogId: catId,
                    SendDataModel: sendDm,
                    Components: comps,
                    Data: dm,
                    Extensions: ext,
                    ComponentExtensions: compExts));
            }
            else if (msg["updateComponents"] is JsonObject uc)
            {
                var sid = uc["surfaceId"]?.GetValue<string>() ?? "default";
                var comps = uc["components"] is JsonArray compArr
                    ? compArr.OfType<JsonObject>().Select(c => (JsonObject)c.DeepClone()).ToList()
                    : new List<JsonObject>();
                var surfCat = surfaceCatalog.TryGetValue(sid, out var sc) ? sc : defaultSurfaceCatalogId;
                var compExts = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
                foreach (var c in comps)
                {
                    if (ReadComponentExtensions(c, v1) is { } ce && c["id"]?.GetValue<string>() is { } cid)
                        compExts[cid] = ce;
                }

                if (coalesced.Count > 0 &&
                    coalesced[^1].SurfaceId == sid &&
                    coalesced[^1].Kind is "create" or "update" &&
                    (coalesced[^1].Kind != "create" || coalesced[^1].Components!.Count == 0))
                {
                    coalesced[^1].Components!.AddRange(comps);
                    if (compExts.Count > 0)
                    {
                        var merged = coalesced[^1].ComponentExtensions is not null
                            ? new Dictionary<string, JsonObject>(coalesced[^1].ComponentExtensions!, StringComparer.Ordinal)
                            : new Dictionary<string, JsonObject>(StringComparer.Ordinal);
                        foreach (var kv in compExts)
                            merged[kv.Key] = kv.Value;
                        coalesced[^1] = coalesced[^1] with { ComponentExtensions = merged };
                    }
                }
                else
                {
                    var hasRoot = comps.Any(c => c["id"]?.GetValue<string>() == "root");
                    if (hasRoot && !surfaceCatalog.ContainsKey(sid))
                    {
                        string? catId = null;
                        if (componentCatalogOverride is not null)
                        {
                            var overrides = new List<string>();
                            foreach (var c in comps)
                            {
                                var ov = componentCatalogOverride(c, null);
                                if (ov is not null && !overrides.Contains(ov, StringComparer.Ordinal))
                                    overrides.Add(ov);
                            }
                            catId = overrides.Count > 1 ? null : defaultSurfaceCatalogId;
                        }
                        else
                        {
                            catId = defaultSurfaceCatalogId;
                        }

                        surfaceCatalog[sid] = catId;
                        coalesced.Add(new CoalescedMessage(
                            Kind: "create",
                            SurfaceId: sid,
                            CatalogId: catId,
                            Components: comps,
                            Data: new JsonObject(),
                            ComponentExtensions: compExts));
                    }
                    else
                    {
                        coalesced.Add(new CoalescedMessage(
                            Kind: "update",
                            SurfaceId: sid,
                            CatalogId: surfCat,
                            Components: comps,
                            DataUpdates: [],
                            ComponentExtensions: compExts));
                    }
                }
            }
            else if (msg["updateDataModel"] is JsonObject udm)
            {
                var sid = udm["surfaceId"]?.GetValue<string>() ?? "default";
                var path = udm["path"]?.GetValue<string>() ?? "/";
                var val = udm["value"]?.DeepClone();
                var surfCat = surfaceCatalog.TryGetValue(sid, out var sc) ? sc : defaultSurfaceCatalogId;

                if (coalesced.Count > 0 && coalesced[^1].SurfaceId == sid && coalesced[^1].Kind == "create")
                {
                    var prev = coalesced[^1];
                    if (path is "/" or "")
                    {
                        if (val is JsonObject valObj)
                        {
                            var newData = prev.Data ?? new JsonObject();
                            foreach (var (k, v) in valObj)
                                newData[k] = v?.DeepClone();
                            coalesced[^1] = prev with { Data = newData };
                        }
                    }
                    else
                    {
                        var newData = prev.Data ?? new JsonObject();
                        ApplyPointer(newData, path, val);
                        coalesced[^1] = prev with { Data = newData };
                    }
                }
                else if (coalesced.Count > 0 && coalesced[^1].SurfaceId == sid && coalesced[^1].Kind == "update")
                {
                    coalesced[^1].DataUpdates!.Add((path, val));
                }
                else
                {
                    coalesced.Add(new CoalescedMessage(
                        Kind: "update",
                        SurfaceId: sid,
                        CatalogId: surfCat,
                        Components: [],
                        DataUpdates: [(path, val)]));
                }
            }
            else if (msg["deleteSurface"] is JsonObject ds)
            {
                var sid = ds["surfaceId"]?.GetValue<string>() ?? "default";
                surfaceCatalog.Remove(sid);
                coalesced.Add(new CoalescedMessage(Kind: "delete", SurfaceId: sid));
            }
            else if (msg["callRendererFunction"] is JsonObject crf)
            {
                coalesced.Add(new CoalescedMessage(
                    Kind: "call",
                    SurfaceId: "",
                    FunctionCallId: crf["functionCallId"]?.GetValue<string>() ?? "",
                    CallFunction: crf["callFunction"] as JsonObject ?? new JsonObject()));
            }
        }

        return coalesced;
    }

    private static JsonObject? ReadMetadataExtensions(JsonObject container)
    {
        if (container["metadata"] is JsonObject meta && meta["extensions"] is JsonObject ext && ext.Count > 0)
            return (JsonObject)ext.DeepClone();
        return null;
    }

    private static JsonObject? ReadComponentExtensions(JsonObject comp, bool v1)
    {
        var meta = ComponentEnvelope.GetEnvelopeValue(comp, "metadata", v1) as JsonObject;
        if (meta?["extensions"] is JsonObject ext && ext.Count > 0)
            return (JsonObject)ext.DeepClone();
        return null;
    }

    private static void ApplyPointer(JsonObject data, string pointer, JsonNode? val)
    {
        var parts = pointer.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            if (val is JsonObject valObj)
            {
                foreach (var (k, v) in valObj)
                    data[k] = v?.DeepClone();
            }
            return;
        }
        var cur = data;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (cur[parts[i]] is not JsonObject nextObj)
            {
                nextObj = new JsonObject();
                cur[parts[i]] = nextObj;
            }
            cur = nextObj;
        }
        cur[parts[^1]] = val?.DeepClone();
    }

    /// <summary>
    /// Normalizes a legacy A2UI v0.8 message (<c>beginRendering</c>, <c>surfaceUpdate</c>, or <c>dataModelUpdate</c>)
    /// into its v0.9+/v1.0 equivalent shape; returns other messages unchanged.
    /// </summary>
    /// <param name="msg">The protocol message to normalize.</param>
    /// <returns>The normalized message object, or <paramref name="msg"/> if already versioned.</returns>
    public static JsonObject NormalizeV08Message(JsonObject msg)
    {
        if (msg["beginRendering"] is JsonObject br)
        {
            var cs = new JsonObject
            {
                ["surfaceId"] = br["surfaceId"]?.GetValue<string>() ?? "default"
            };
            if (br["catalogId"] is not null)
                cs["catalogId"] = br["catalogId"]!.DeepClone();
            return new JsonObject { ["createSurface"] = cs };
        }
        if (msg["surfaceUpdate"] is JsonObject su)
        {
            var comps = new JsonArray();
            if (su["components"] is JsonArray rawComps)
            {
                foreach (var c in rawComps.OfType<JsonObject>())
                    comps.Add((JsonNode)NormalizeV08Component(c));
            }
            return new JsonObject
            {
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = su["surfaceId"]?.GetValue<string>() ?? "default",
                    ["components"] = comps
                }
            };
        }
        if (msg["dataModelUpdate"] is JsonObject dmu)
        {
            return new JsonObject
            {
                ["updateDataModel"] = new JsonObject
                {
                    ["surfaceId"] = dmu["surfaceId"]?.GetValue<string>() ?? "default",
                    ["path"] = dmu["path"]?.GetValue<string>() ?? "/",
                    ["value"] = ConvertV08Contents(dmu["contents"] as JsonArray)
                }
            };
        }
        return msg;
    }

    private static JsonObject NormalizeV08Component(JsonObject comp)
    {
        if (comp["component"] is not JsonObject inner || inner.Count != 1)
            return (JsonObject)comp.DeepClone();

        var first = inner.First();
        var compType = first.Key;
        var props = first.Value as JsonObject ?? new JsonObject();
        var flat = new JsonObject
        {
            ["id"] = comp["id"]?.GetValue<string>() ?? "",
            ["component"] = compType
        };
        if (comp["weight"] is not null)
            flat["weight"] = comp["weight"]!.DeepClone();

        foreach (var (k, v) in props)
            flat[k] = ConvertV08Value(k, v);

        return flat;
    }

    private static JsonNode? ConvertV08Value(string key, JsonNode? val)
    {
        if (val is JsonObject obj)
        {
            if (obj.Count == 1)
            {
                if (obj.ContainsKey("literalString")) return obj["literalString"]?.DeepClone();
                if (obj.ContainsKey("literalNumber")) return obj["literalNumber"]?.DeepClone();
                if (obj.ContainsKey("literalBoolean")) return obj["literalBoolean"]?.DeepClone();
                if (obj.ContainsKey("literalArray")) return obj["literalArray"]?.DeepClone();
                if (obj.ContainsKey("explicitList")) return obj["explicitList"]?.DeepClone();
                if (obj.ContainsKey("template") && obj["template"] is JsonObject tmpl)
                {
                    return new JsonObject
                    {
                        ["path"] = tmpl["dataBinding"]?.GetValue<string>() ?? "",
                        ["componentId"] = tmpl["componentId"]?.GetValue<string>() ?? ""
                    };
                }
            }
            if (key == "action" && obj.ContainsKey("name") && !obj.ContainsKey("event"))
            {
                var evt = new JsonObject { ["name"] = obj["name"]?.DeepClone() };
                if (obj["context"] is JsonArray ctxList)
                {
                    var ctxDict = new JsonObject();
                    foreach (var item in ctxList.OfType<JsonObject>())
                    {
                        if (item["key"]?.GetValue<string>() is { } ck)
                            ctxDict[ck] = ConvertV08Value(ck, item["value"]);
                    }
                    evt["context"] = ctxDict;
                }
                else if (obj["context"] is JsonObject ctxObj)
                {
                    var ctxDict = new JsonObject();
                    foreach (var (ck, cv) in ctxObj)
                        ctxDict[ck] = ConvertV08Value(ck, cv);
                    evt["context"] = ctxDict;
                }
                return new JsonObject { ["event"] = evt };
            }

            var res = new JsonObject();
            foreach (var (k, v) in obj)
                res[k] = ConvertV08Value(k, v);
            return res;
        }
        if (val is JsonArray arr)
        {
            var resArr = new JsonArray();
            foreach (var item in arr)
                resArr.Add(ConvertV08Value(key, item));
            return resArr;
        }
        return val?.DeepClone();
    }

    private static JsonObject ConvertV08Contents(JsonArray? contents)
    {
        var result = new JsonObject();
        if (contents is null) return result;
        foreach (var entry in contents.OfType<JsonObject>())
        {
            var key = entry["key"]?.GetValue<string>();
            if (string.IsNullOrEmpty(key)) continue;
            if (entry.ContainsKey("valueString"))
                result[key] = entry["valueString"]?.DeepClone();
            else if (entry.ContainsKey("valueNumber"))
                result[key] = entry["valueNumber"]?.DeepClone();
            else if (entry.ContainsKey("valueBoolean"))
                result[key] = entry["valueBoolean"]?.DeepClone();
            else if (entry["valueMap"] is JsonArray vm)
                result[key] = ConvertV08Contents(vm);
        }
        return result;
    }
}
