using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.Shared;

/// <summary>
/// Extracts and indexes component, function, and system-function schema metadata from an <see cref="A2uiCatalog"/>.
/// </summary>
public sealed class CatalogSchemaHelper
{
    private const string StandardCatalogIdDescription =
        "The catalog ID for this component, overriding any surface-level default catalogId.";

    private static readonly Regex CommonDefRegex = new(
        @"(?:^|/)common_types\.json#/(?:\$defs|definitions)/(\w+)$",
        RegexOptions.Compiled);

    private static readonly Regex LocalDefRegex = new(
        @"^#/(?:\$defs|definitions)/(\w+)$",
        RegexOptions.Compiled);

    private static readonly Lazy<HashSet<string>> PreservedCommonDefNamesLazy =
        new(LoadPreservedCommonDefNames);

    private static readonly HashSet<string> EnvelopeMixinNames = new(StringComparer.Ordinal)
    {
        "catalogId",
        "metadata",
        "accessibility",
        "checks",
    };

    private static readonly HashSet<string> AtEnvelopeMixinKeys = new(StringComparer.Ordinal)
    {
        "@catalogId",
        "@metadata",
        "@accessibility",
        "@checks",
    };

    private static readonly Dictionary<string, string> RefToTypeMap = new(StringComparer.Ordinal)
    {
        ["DynamicString"] = "string",
        ["DynamicNumber"] = "number",
        ["DynamicBoolean"] = "boolean",
        ["DynamicStringList"] = "string[]",
        ["ChildList"] = "ChildList",
        ["ComponentId"] = "Child",
        ["Action"] = "Action",
        ["AccessibilityAttributes"] = "object",
        ["Checkable"] = "CheckRule[]",
    };

    private readonly A2uiCatalog _catalog;
    private readonly JsonObject _commonDefs = [];

    public A2uiCatalog CatalogModel => _catalog;
    public JsonObject Catalog { get; private set; } = new();
    public string ProtocolVersion { get; }
    public bool AtLeastV10 => A2uiVersionExtensions.IsAtLeastVersion(ProtocolVersion, "1.0");
    public string PathKey => AtLeastV10 ? "@path" : "path";
    public string CallKey => AtLeastV10 ? "@call" : "call";
    public bool CommonTypesLoaded { get; private set; }
    public Dictionary<string, JsonObject> Components { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, JsonObject> Functions { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, JsonObject> SystemFunctions { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<string>> ComponentPropOrder { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<string>> FunctionPropOrder { get; } = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, List<string>> ComponentProperties => ComponentPropOrder;
    public IReadOnlyDictionary<string, List<string>> FunctionProperties => FunctionPropOrder;
    public Dictionary<string, List<string>> SystemFunctionPropOrder { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<string>> ComponentRequired { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<string>> FunctionRequired { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<string>> SystemFunctionRequired { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> FunctionReturnTypes { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, bool> ComponentIsCheckable { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, HashSet<string>> CustomEnvelopeProperties { get; } = new(StringComparer.Ordinal);
    public Dictionary<(string Component, string Property), List<JsonNode?>> ComponentPropertyEnums { get; } = new();

    public CatalogSchemaHelper(A2uiCatalog catalog, string? protocolVersion = null)
    {
        _catalog = catalog;
        ProtocolVersion = protocolVersion ?? catalog.Version.CanonicalValue();
        LoadSchemas();
    }

    public static string? CommonDefName(string? refStr)
    {
        if (string.IsNullOrEmpty(refStr))
        {
            return null;
        }

        var m = CommonDefRegex.Match(refStr);
        if (m.Success)
        {
            return m.Groups[1].Value;
        }

        var localMatch = LocalDefRegex.Match(refStr);
        if (localMatch.Success && PreservedCommonDefNamesLazy.Value.Contains(localMatch.Groups[1].Value))
        {
            return localMatch.Groups[1].Value;
        }

        return null;
    }

    private static HashSet<string> LoadPreservedCommonDefNames()
    {
        var names = new HashSet<string>(StringComparer.Ordinal)
        {
            "ComponentCommon",
            "ComponentCommonMetadata",
            "Checkable",
            "Child",
        };
        foreach (var version in new[] { "0.9", "1.0" })
        {
            var doc = SchemaPruning.LoadCommonTypesSchema(version);
            var defs = doc?["$defs"] as JsonObject ?? doc?["definitions"] as JsonObject;
            if (defs is not null)
            {
                foreach (var (k, _) in defs)
                {
                    names.Add(k);
                }
            }
        }

        return names;
    }

    private void LoadSchemas()
    {
        var commonData = SchemaPruning.LoadCommonTypesSchema(ProtocolVersion);
        var defs = commonData?["$defs"] as JsonObject ?? commonData?["definitions"] as JsonObject;
        if (defs is not null)
        {
            foreach (var (k, v) in defs)
            {
                if (v is JsonObject defObj)
                {
                    _commonDefs[k] = (JsonObject)defObj.DeepClone();
                }
            }

            CommonTypesLoaded = _commonDefs.Count > 0;
        }

        LoadSystemFunctions();

        var rawCatDoc = _catalog.ToJson();
        Catalog = InlineLocalRefs(rawCatDoc, rawCatDoc) as JsonObject ?? rawCatDoc;

        if (Catalog["components"] is JsonObject comps)
        {
            foreach (var (k, v) in comps)
            {
                if (v is JsonObject compObj)
                {
                    Components[k] = compObj;
                }
            }
        }

        if (Catalog["functions"] is JsonObject fnMap)
        {
            foreach (var (k, v) in fnMap)
            {
                if (v is JsonObject fnObj)
                {
                    Functions[k] = fnObj;
                }
            }
        }
        else if (Catalog["functions"] is JsonArray fnList)
        {
            foreach (var item in fnList)
            {
                if (item is JsonObject fnObj && fnObj["name"] is JsonValue nv && nv.TryGetValue<string>(out var name))
                {
                    Functions[name] = fnObj;
                }
            }
        }

        foreach (var (name, schema) in Components)
        {
            var props = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
            var propOrder = new List<string>();
            var reqs = new List<string>();
            var isCheckable = false;

            foreach (var sub in OrderedComponentSubSchemas(schema))
            {
                if (sub["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refStr) &&
                    refStr.Contains("Checkable", StringComparison.Ordinal))
                {
                    isCheckable = true;
                }

                if (sub["properties"] is JsonObject subProps)
                {
                    foreach (var (pk, pv) in subProps)
                    {
                        if (!props.ContainsKey(pk) && pv is JsonObject pvObj)
                        {
                            props[pk] = pvObj;
                            propOrder.Add(pk);
                        }
                    }
                }

                if (sub["required"] is JsonArray subReqs)
                {
                    foreach (var r in subReqs)
                    {
                        if (r is JsonValue reqVal && reqVal.TryGetValue<string>(out var rs) && !reqs.Contains(rs, StringComparer.Ordinal))
                        {
                            reqs.Add(rs);
                        }
                    }
                }
            }

            if (props.ContainsKey("@checks") ||
                (props.TryGetValue("checks", out var checksProp) && IsStandardChecksSchema(checksProp)))
            {
                isCheckable = true;
            }

            var customEnvelope = EnvelopeMixinNames.Where(k => props.ContainsKey(k)).ToHashSet(StringComparer.Ordinal);
            if (customEnvelope.Contains("checks") && IsStandardChecksSchema(props["checks"]))
            {
                customEnvelope.Remove("checks");
            }

            if (customEnvelope.Contains("catalogId") && IsStandardCatalogIdSchema(props["catalogId"]))
            {
                customEnvelope.Remove("catalogId");
            }

            if (customEnvelope.Contains("metadata") && IsStandardMetadataSchema(props["metadata"]))
            {
                customEnvelope.Remove("metadata");
            }

            if (customEnvelope.Contains("accessibility") && IsStandardAccessibilitySchema(props["accessibility"]))
            {
                customEnvelope.Remove("accessibility");
            }

            var excluded = new HashSet<string>(AtEnvelopeMixinKeys, StringComparer.Ordinal)
            {
                "component",
                "id",
            };
            foreach (var envKey in new[] { "catalogId", "metadata", "accessibility" })
            {
                if (!customEnvelope.Contains(envKey))
                {
                    excluded.Add(envKey);
                }
            }

            if (isCheckable && !customEnvelope.Contains("checks"))
            {
                excluded.Add("checks");
            }

            var orderedKeys = propOrder.Where(k => !excluded.Contains(k)).ToList();

            foreach (var k in orderedKeys)
            {
                var enumVal = FindEnum(GetPropertySchema(name, k));
                if (enumVal is { Count: > 0 })
                {
                    ComponentPropertyEnums[(name, k)] = enumVal;
                }
            }

            if (isCheckable && !customEnvelope.Contains("checks"))
            {
                orderedKeys.Add("checks");
            }

            ComponentPropOrder[name] = orderedKeys;
            ComponentRequired[name] = reqs.Where(k => !excluded.Contains(k)).ToList();
            ComponentIsCheckable[name] = isCheckable;
            CustomEnvelopeProperties[name] = customEnvelope;
        }

        foreach (var (fnName, fnSchema) in Functions)
        {
            var (propsList, reqs) = ExtractFunctionSignature(fnSchema);
            FunctionPropOrder[fnName] = propsList;
            FunctionRequired[fnName] = reqs;
            FunctionReturnTypes[fnName] = fnSchema["returnType"] is JsonValue rtv && rtv.TryGetValue<string>(out var rt)
                ? rt
                : "any";
        }

        foreach (var (sysName, sysSchema) in SystemFunctions)
        {
            var (propsList, reqs) = ExtractFunctionSignature(sysSchema);
            SystemFunctionPropOrder[sysName] = propsList;
            SystemFunctionRequired[sysName] = reqs;
            FunctionReturnTypes[sysName] = sysSchema["returnType"] is JsonValue rtv && rtv.TryGetValue<string>(out var rt)
                ? rt
                : "any";
        }
    }

    private void LoadSystemFunctions()
    {
        foreach (var (_, schemaNode) in _commonDefs)
        {
            if (schemaNode is not JsonObject schema)
            {
                continue;
            }

            if (schema["properties"] is JsonObject props &&
                props["@call"] is JsonObject callProp &&
                callProp["const"] is JsonValue cv &&
                cv.TryGetValue<string>(out var fnName) &&
                fnName.StartsWith('@'))
            {
                SystemFunctions[fnName] = schema;
            }
        }
    }

    private static (List<string> Props, List<string> Required) ExtractFunctionSignature(JsonObject schema)
    {
        var subSchemas = new List<JsonObject> { schema };
        if (schema["allOf"] is JsonArray allOf)
        {
            subSchemas.AddRange(allOf.OfType<JsonObject>());
        }

        var props = new List<string>();
        var seenProps = new HashSet<string>(StringComparer.Ordinal);
        var reqs = new List<string>();

        foreach (var sub in subSchemas)
        {
            var argsObj = (sub["properties"] as JsonObject)?["args"] as JsonObject
                ?? sub["args"] as JsonObject
                ?? sub["parameters"] as JsonObject;
            if (argsObj is null)
            {
                continue;
            }

            if (argsObj["properties"] is JsonObject argsProps)
            {
                foreach (var kv in argsProps)
                {
                    if (seenProps.Add(kv.Key))
                    {
                        props.Add(kv.Key);
                    }
                }
            }

            if (argsObj["required"] is JsonArray reqArr)
            {
                foreach (var r in reqArr)
                {
                    if (r is JsonValue rv && rv.TryGetValue<string>(out var rs) && !reqs.Contains(rs, StringComparer.Ordinal))
                    {
                        reqs.Add(rs);
                    }
                }
            }
        }

        return (props, reqs);
    }

    private static List<JsonObject> OrderedComponentSubSchemas(JsonObject schema)
    {
        var specific = new List<JsonObject>();
        var common = new List<JsonObject>();
        var visited = new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);

        void Visit(JsonNode? node, bool isRoot)
        {
            if (node is not JsonObject obj || !visited.Add(obj))
            {
                return;
            }

            var props = obj["properties"] as JsonObject;
            var isSpecific = props is not null && props.ContainsKey("component");
            if (isSpecific)
            {
                specific.Add(obj);
            }
            else if (!isRoot || props is not null || obj.ContainsKey("required") || obj.ContainsKey("$ref"))
            {
                common.Add(obj);
            }

            if (obj["allOf"] is JsonArray allOf)
            {
                foreach (var sub in allOf)
                {
                    Visit(sub, isRoot: false);
                }
            }
        }

        Visit(schema, isRoot: true);
        var result = new List<JsonObject>(specific.Count + common.Count);
        result.AddRange(specific);
        result.AddRange(common);
        return result;
    }

    private static JsonNode? InlineLocalRefs(
        JsonNode? schema,
        JsonObject root,
        HashSet<string>? activeRefs = null)
    {
        activeRefs ??= new HashSet<string>(StringComparer.Ordinal);
        if (schema is JsonObject obj)
        {
            if (obj["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refStr) &&
                refStr.StartsWith("#/", StringComparison.Ordinal))
            {
                if (CommonDefName(refStr) is not null)
                {
                    var preserved = new JsonObject();
                    foreach (var kv in obj)
                    {
                        preserved[kv.Key] = InlineLocalRefs(kv.Value, root, activeRefs);
                    }

                    return preserved;
                }

                if (!activeRefs.Contains(refStr))
                {
                    var target = ResolveJsonPointerStatic(root, refStr);
                    if (target is JsonObject targetObj)
                    {
                        var nextRefs = new HashSet<string>(activeRefs, StringComparer.Ordinal) { refStr };
                        var inlinedTarget = InlineLocalRefs(targetObj.DeepClone(), root, nextRefs) as JsonObject ?? new JsonObject();
                        foreach (var kv in obj)
                        {
                            if (kv.Key != "$ref")
                            {
                                inlinedTarget[kv.Key] = InlineLocalRefs(kv.Value, root, activeRefs);
                            }
                        }

                        return inlinedTarget;
                    }
                }
            }

            var clone = new JsonObject();
            foreach (var kv in obj)
            {
                clone[kv.Key] = InlineLocalRefs(kv.Value, root, activeRefs);
            }

            return clone;
        }

        if (schema is JsonArray arr)
        {
            var cloneArr = new JsonArray();
            foreach (var item in arr)
            {
                cloneArr.Add(InlineLocalRefs(item, root, activeRefs));
            }

            return cloneArr;
        }

        return schema?.DeepClone();
    }

    private static JsonNode? ResolveJsonPointerStatic(JsonObject root, string pointer)
    {
        if (!pointer.StartsWith("#/", StringComparison.Ordinal))
        {
            return null;
        }

        JsonNode? current = root;
        foreach (var part in pointer[2..].Split('/'))
        {
            if (current is not JsonObject obj)
            {
                return null;
            }

            var unescaped = part.Replace("~1", "/").Replace("~0", "~");
            if (!obj.TryGetPropertyValue(unescaped, out current))
            {
                return null;
            }
        }

        return current;
    }

    private static bool IsStandardChecksSchema(JsonObject? schema)
    {
        if (schema is null)
        {
            return false;
        }

        if (schema["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refStr) &&
            refStr.EndsWith("/Checkable", StringComparison.Ordinal))
        {
            return true;
        }

        return schema["items"] is JsonObject items &&
               items["$ref"] is JsonValue irv &&
               irv.TryGetValue<string>(out var itemRef) &&
               itemRef.EndsWith("/CheckRule", StringComparison.Ordinal);
    }

    private static bool IsStandardCatalogIdSchema(JsonObject? schema) =>
        schema?["description"] is JsonValue dv &&
        dv.TryGetValue<string>(out var desc) &&
        desc == StandardCatalogIdDescription;

    private static bool IsStandardMetadataSchema(JsonObject? schema) =>
        schema is not null &&
        schema["properties"] is JsonObject props &&
        props.Count == 1 &&
        props.ContainsKey("extensions") &&
        schema["additionalProperties"] is JsonValue av &&
        av.TryGetValue<bool>(out var allow) &&
        !allow;

    private static bool IsStandardAccessibilitySchema(JsonObject? schema)
    {
        if (schema is null)
        {
            return false;
        }

        if (schema["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refStr) &&
            refStr.EndsWith("/AccessibilityAttributes", StringComparison.Ordinal))
        {
            return true;
        }

        return schema["properties"] is JsonObject props &&
               props.ContainsKey("label") &&
               props.ContainsKey("description") &&
               schema["additionalProperties"] is JsonValue av &&
               av.TryGetValue<bool>(out var allow) &&
               !allow;
    }

    private static List<JsonNode?>? FindEnum(JsonObject? schema, HashSet<JsonObject>? visited = null)
    {
        if (schema is null)
        {
            return null;
        }

        visited ??= new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        if (!visited.Add(schema))
        {
            return null;
        }

        if (schema["enum"] is JsonArray enumArr)
        {
            return enumArr.Select(e => e?.DeepClone()).ToList();
        }

        foreach (var k in new[] { "oneOf", "anyOf", "allOf" })
        {
            if (schema[k] is JsonArray arr)
            {
                foreach (var sub in arr.OfType<JsonObject>())
                {
                    var res = FindEnum(sub, visited);
                    if (res is { Count: > 0 })
                    {
                        return res;
                    }
                }
            }
        }

        return null;
    }

    public JsonObject ResolveRef(JsonObject schemaObj)
    {
        if (schemaObj["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refVal) &&
            refVal.Contains("#/$defs/", StringComparison.Ordinal))
        {
            var defName = refVal.Split("#/$defs/")[1];
            if (_commonDefs[defName] is JsonObject defObj)
            {
                return defObj;
            }

            if (Catalog["$defs"] is JsonObject catDefs &&
                catDefs[defName] is JsonObject catDefObj)
            {
                return catDefObj;
            }
        }

        return schemaObj;
    }

    public JsonObject? ResolveItemSchema(JsonObject? schema) =>
        schema is null ? null : ResolveSchemaAt(schema, prop: null);

    public JsonObject? ResolvePropertySchema(JsonObject? schema, string name) =>
        schema is null ? null : ResolveSchemaAt(schema, prop: name);

    private JsonObject? ResolveSchemaAt(JsonObject schema, string? prop)
    {
        var visited = new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);

        JsonObject? Resolve(JsonObject? s, bool inCommonTypes)
        {
            if (s is null || !visited.Add(s))
            {
                return null;
            }

            if (prop is null)
            {
                if (s["items"] is JsonObject items)
                {
                    return items;
                }
            }
            else
            {
                if (s["properties"] is JsonObject props && props[prop] is JsonObject declared)
                {
                    return declared;
                }

                if (s["additionalProperties"] is JsonObject additional)
                {
                    return additional;
                }
            }

            if (s["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refStr))
            {
                JsonObject? found = null;
                var m = CommonDefRegex.Match(refStr);
                if (m.Success)
                {
                    var defName = m.Groups[1].Value;
                    found = Resolve(_commonDefs[defName] as JsonObject, true);
                }
                else if (inCommonTypes && (refStr.StartsWith("#/$defs/", StringComparison.Ordinal) ||
                                           refStr.StartsWith("#/definitions/", StringComparison.Ordinal)))
                {
                    var defName = refStr.StartsWith("#/$defs/", StringComparison.Ordinal) ? refStr[8..] : refStr[14..];
                    found = Resolve(_commonDefs[defName] as JsonObject, true);
                }
                else if (refStr.StartsWith("#/", StringComparison.Ordinal))
                {
                    found = Resolve(ResolveJsonPointerStatic(Catalog, refStr) as JsonObject, false);
                }
                else if (refStr.StartsWith("catalog.json#/", StringComparison.Ordinal))
                {
                    found = Resolve(ResolveJsonPointerStatic(Catalog, refStr[12..]) as JsonObject, false);
                }

                if (found is not null)
                {
                    return found;
                }
            }

            foreach (var combinator in new[] { "allOf", "oneOf", "anyOf" })
            {
                if (s[combinator] is JsonArray subs)
                {
                    foreach (var sub in subs.OfType<JsonObject>())
                    {
                        var found = Resolve(sub, inCommonTypes);
                        if (found is not null)
                        {
                            return found;
                        }
                    }
                }
            }

            return null;
        }

        return Resolve(schema, false);
    }

    public IReadOnlyList<string> GetComponentProperties(string compName) =>
        ComponentPropOrder.TryGetValue(compName, out var list) ? list : [];

    public IReadOnlySet<string> GetCustomEnvelopeProperties(string compName) =>
        CustomEnvelopeProperties.TryGetValue(compName, out var set) ? set : new HashSet<string>(StringComparer.Ordinal);

    public IReadOnlyList<string> GetFunctionProperties(string fnName)
    {
        if (FunctionPropOrder.TryGetValue(fnName, out var list))
        {
            return list;
        }

        return SystemFunctionPropOrder.TryGetValue(fnName, out var sysList) ? sysList : [];
    }

    public IReadOnlyList<string> GetComponentRequired(string compName) =>
        ComponentRequired.TryGetValue(compName, out var list) ? list : [];

    public IReadOnlyList<string> GetFunctionRequired(string fnName)
    {
        if (FunctionRequired.TryGetValue(fnName, out var list))
        {
            return list;
        }

        return SystemFunctionRequired.TryGetValue(fnName, out var sysList) ? sysList : [];
    }

    public string GetFunctionReturnType(string fnName) =>
        FunctionReturnTypes.TryGetValue(fnName, out var rt) ? rt : "any";

    public string? GetComponentDescription(string name)
    {
        if (!Components.TryGetValue(name, out var schema))
        {
            return null;
        }

        if (schema["description"] is JsonValue dv && dv.TryGetValue<string>(out var desc))
        {
            return desc;
        }

        if (schema["allOf"] is JsonArray allOf)
        {
            foreach (var sub in allOf.OfType<JsonObject>())
            {
                if (sub["description"] is JsonValue sdv && sdv.TryGetValue<string>(out var sdesc))
                {
                    return sdesc;
                }
            }
        }

        return null;
    }

    public string? GetFunctionDescription(string name)
    {
        var schema = GetFunctionSchema(name);
        return schema?["description"] is JsonValue dv && dv.TryGetValue<string>(out var desc)
            ? desc
            : null;
    }

    public JsonObject? GetFunctionSchema(string name)
    {
        if (Functions.TryGetValue(name, out var fn))
        {
            return fn;
        }

        return SystemFunctions.TryGetValue(name, out var sysFn) ? sysFn : null;
    }

    public JsonObject? GetPropertySchema(string compName, string propName)
    {
        if (!Components.TryGetValue(compName, out var compSchema))
        {
            return null;
        }

        if (compSchema["properties"] is JsonObject ownProps && ownProps[propName] is JsonObject ownPropObj)
        {
            return ownPropObj;
        }

        foreach (var sub in OrderedComponentSubSchemas(compSchema))
        {
            if (sub["properties"] is JsonObject subProps && subProps[propName] is JsonObject subPropObj)
            {
                return subPropObj;
            }
        }

        return null;
    }

    public JsonObject? GetFunctionPropertySchema(string fnName, string propName)
    {
        var fnSchema = GetFunctionSchema(fnName);
        if (fnSchema is null)
        {
            return null;
        }

        var subSchemas = new List<JsonObject> { fnSchema };
        if (fnSchema["allOf"] is JsonArray allOf)
        {
            subSchemas.AddRange(allOf.OfType<JsonObject>());
        }

        foreach (var sub in subSchemas)
        {
            var argsObj = (sub["properties"] as JsonObject)?["args"] as JsonObject ?? sub["args"] as JsonObject;
            if (argsObj?["properties"] is JsonObject props && props[propName] is JsonObject propObj)
            {
                return propObj;
            }
        }

        return null;
    }

    public bool AcceptsNumber(JsonObject? propSchema, int depth = 0) =>
        AcceptsNumberCore(propSchema, depth, new HashSet<JsonObject>(ReferenceEqualityComparer.Instance));

    private bool AcceptsNumberCore(JsonObject? propSchema, int depth, HashSet<JsonObject> visited)
    {
        if (propSchema is null || depth > 8)
        {
            return true;
        }

        if (!visited.Add(propSchema))
        {
            return false;
        }

        if (!CommonTypesLoaded && propSchema["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refStr) &&
            refStr.Contains("common_types.json", StringComparison.Ordinal))
        {
            return true;
        }

        var resolved = ResolveRef(propSchema);
        if (!ReferenceEquals(resolved, propSchema) && !visited.Add(resolved))
        {
            return false;
        }

        if (resolved["type"] is JsonValue typeVal &&
            typeVal.TryGetValue<string>(out var propType) &&
            propType is "number" or "integer")
        {
            return true;
        }

        if (resolved["type"] is JsonArray typeArr &&
            typeArr.Any(t => t is JsonValue tv && tv.TryGetValue<string>(out var s) && s is "number" or "integer"))
        {
            return true;
        }

        foreach (var key in new[] { "oneOf", "anyOf", "allOf" })
        {
            if (resolved[key] is JsonArray branches)
            {
                foreach (var sub in branches)
                {
                    if (sub is JsonObject subObj && AcceptsNumberCore(subObj, depth + 1, visited))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    public List<JsonNode?> GetPropertyEnum(string compName, string propName)
    {
        if (ComponentPropertyEnums.TryGetValue((compName, propName), out var enums))
        {
            return enums;
        }

        return [];
    }

    public string? GetPropertyType(string compName, string propName)
    {
        var propSchema = GetPropertySchema(compName, propName);
        if (propSchema is null)
        {
            return null;
        }

        var visited = new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);

        string? CrawlRef(JsonObject? s)
        {
            if (s is null || !visited.Add(s))
            {
                return null;
            }

            if (s["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var r))
            {
                if (r.Contains("ChildList", StringComparison.Ordinal))
                {
                    return "ChildList";
                }

                if (r.Contains("Child", StringComparison.Ordinal) || r.Contains("ComponentId", StringComparison.Ordinal))
                {
                    return "Child";
                }

                if (r.Contains("Action", StringComparison.Ordinal))
                {
                    return "Action";
                }
            }

            if (IsFlattenedAction(s))
            {
                return "Action";
            }

            foreach (var k in new[] { "oneOf", "anyOf", "allOf" })
            {
                if (s[k] is JsonArray arr)
                {
                    foreach (var sub in arr.OfType<JsonObject>())
                    {
                        var res = CrawlRef(sub);
                        if (res is not null)
                        {
                            return res;
                        }
                    }
                }
            }

            return null;
        }

        return CrawlRef(propSchema) ?? FormatType(propSchema);
    }

    public string FormatType(JsonObject propSchema) =>
        FormatTypeCore(propSchema, new HashSet<JsonObject>(ReferenceEqualityComparer.Instance));

    private string FormatTypeCore(JsonObject propSchema, HashSet<JsonObject> visited)
    {
        if (!visited.Add(propSchema))
        {
            return "any";
        }

        try
        {
            if (propSchema["$ref"] is JsonValue refVal &&
                refVal.TryGetValue<string>(out var refValStr) &&
                refValStr.Contains("#/$defs/", StringComparison.Ordinal))
            {
                var defName = refValStr.Split("#/$defs/")[1];
                if (RefToTypeMap.TryGetValue(defName, out var mapped))
                {
                    return mapped;
                }
            }

            var resolved = ResolveRef(propSchema);
            if (!ReferenceEquals(resolved, propSchema) && !visited.Add(resolved))
            {
                return "any";
            }

            try
            {
                if (resolved["enum"] is JsonArray enumArr)
                {
                    var items = enumArr.Select(e => e is JsonValue jv && jv.TryGetValue<string>(out var s) ? $"\"{s}\"" : e?.ToJsonString() ?? "null");
                    return string.Join("|", items);
                }

                foreach (var key in new[] { "oneOf", "anyOf" })
                {
                    if (resolved[key] is JsonArray branches)
                    {
                        foreach (var sub in branches)
                        {
                            if (sub is JsonObject subObj && subObj["enum"] is JsonArray subEnum)
                            {
                                var items = subEnum.Select(e => e is JsonValue jv && jv.TryGetValue<string>(out var s) ? $"\"{s}\"" : e?.ToJsonString() ?? "null");
                                return string.Join("|", items);
                            }
                        }
                    }
                }

                string? t = null;
                if (resolved["type"] is JsonValue tv && tv.TryGetValue<string>(out var ts))
                {
                    t = ts;
                }
                else if (resolved["type"] is JsonArray typeArr)
                {
                    var typeNames = typeArr
                        .OfType<JsonValue>()
                        .Select(item => item.TryGetValue<string>(out var itemStr) ? itemStr : null)
                        .Where(s => !string.IsNullOrEmpty(s))
                        .ToList();
                    if (typeNames.Count > 0)
                    {
                        return string.Join("|", typeNames);
                    }
                }

                if (t == "array")
                {
                    if (resolved["items"] is JsonObject itemsObj)
                    {
                        var itemType = FormatTypeCore(itemsObj, visited);
                        return $"{itemType}[]";
                    }

                    return "array";
                }

                if (t == "object")
                {
                    if (resolved["properties"] is JsonObject objProps && objProps.Count > 0)
                    {
                        var parts = objProps.Select(kv => $"{kv.Key}: {(kv.Value is JsonObject vo ? FormatTypeCore(vo, visited) : "any")}");
                        return "{" + string.Join(", ", parts) + "}";
                    }

                    return "object";
                }

                return t ?? "any";
            }
            finally
            {
                if (!ReferenceEquals(resolved, propSchema))
                {
                    visited.Remove(resolved);
                }
            }
        }
        finally
        {
            visited.Remove(propSchema);
        }
    }

    internal static bool IsObjectOrRefSchema(JsonNode? node)
    {
        if (node is not JsonObject obj)
        {
            return false;
        }

        if (obj["$ref"] is JsonValue rv && rv.TryGetValue<string>(out _))
        {
            return true;
        }

        if (obj["type"] is JsonValue tv && tv.TryGetValue<string>(out var t) && t == "object")
        {
            return true;
        }

        if (obj["properties"] is JsonObject)
        {
            return true;
        }

        foreach (var k in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (obj[k] is JsonArray arr && arr.Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsFlattenedAction(JsonObject schema)
    {
        if (schema["type"] is JsonValue tv && tv.TryGetValue<string>(out var t) && t != "object")
        {
            return false;
        }

        if (schema["properties"] is not JsonObject props || props.Count != 1 ||
            schema["required"] is not JsonArray reqs)
        {
            return false;
        }

        var key = props.First().Key;
        if (key is not ("event" or "functionCall"))
        {
            return false;
        }

        var reqHasKey = reqs.Any(r => r is JsonValue rv && rv.TryGetValue<string>(out var rs) && rs == key);
        return reqHasKey && IsObjectOrRefSchema(props[key]);
    }

    public static bool IsActionSlot(JsonObject? propSchema) =>
        IsActionSlotCore(propSchema, new HashSet<JsonObject>(ReferenceEqualityComparer.Instance));

    private static bool IsActionSlotCore(JsonObject? propSchema, HashSet<JsonObject> visited)
    {
        if (propSchema is null || !visited.Add(propSchema))
        {
            return false;
        }

        var actionRef = propSchema["$ref"] is JsonValue arv && arv.TryGetValue<string>(out var ars) ? ars : null;
        if (CommonDefName(actionRef) == "Action" ||
            IsFlattenedAction(propSchema))
        {
            return true;
        }

        foreach (var k in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (propSchema[k] is JsonArray subs &&
                subs.OfType<JsonObject>().Any(sub => IsActionSlotCore(sub, visited)))
            {
                return true;
            }
        }

        return propSchema["properties"] is JsonObject props &&
               props.ContainsKey("event") &&
               props.ContainsKey("functionCall");
    }
}
