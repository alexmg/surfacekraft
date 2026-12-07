using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Pre-analyzed specification of component child reference properties for a single component type.
/// </summary>
public sealed class ComponentRefSpec
{
    /// <summary>JSON property name used for child template component identifiers.</summary>
    public const string ComponentIdKey = "componentId";

    /// <summary>JSON property name used for single child component references.</summary>
    public const string ChildKey = "child";

    private static readonly IReadOnlyList<string> RefTailSuffixes =
    [
        $"/{ComponentIdKey}",
        "/ComponentId",
        $"/{ChildKey}",
        "/Child",
        "/ChildList",
    ];

    /// <summary>
    /// Initializes a new <see cref="ComponentRefSpec"/>.
    /// </summary>
    public ComponentRefSpec(
        IReadOnlySet<string>? singleRefs = null,
        IReadOnlySet<string>? listRefs = null,
        IReadOnlyDictionary<string, IReadOnlySet<string>>? objectArrayChildFields = null,
        IReadOnlyDictionary<string, IReadOnlySet<string>>? nestedObjectChildFields = null)
    {
        SingleRefs = singleRefs ?? new HashSet<string>(StringComparer.Ordinal);
        ListRefs = listRefs ?? new HashSet<string>(StringComparer.Ordinal);
        ObjectArrayChildFields = objectArrayChildFields ??
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        NestedObjectChildFields = nestedObjectChildFields ??
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
    }

    /// <summary>Gets property names that hold single child component ID references.</summary>
    public IReadOnlySet<string> SingleRefs { get; }

    /// <summary>Gets property names that hold lists or structures of child component references.</summary>
    public IReadOnlySet<string> ListRefs { get; }

    /// <summary>Gets child-reference field names inside object-array properties, keyed by property name.</summary>
    public IReadOnlyDictionary<string, IReadOnlySet<string>> ObjectArrayChildFields { get; }

    /// <summary>Gets child-reference field names inside nested object properties, keyed by property name.</summary>
    public IReadOnlyDictionary<string, IReadOnlySet<string>> NestedObjectChildFields { get; }

    /// <summary>
    /// Extracts referenced child component IDs and their property paths from component properties <paramref name="props"/>.
    /// </summary>
    public IEnumerable<(string RefId, string PropertyPath)> ExtractChildReferences(JsonObject props)
    {
        foreach (var propName in SingleRefs)
        {
            if (props.TryGetPropertyValue(propName, out var val) && val is not null)
            {
                if (val is JsonValue sv && sv.TryGetValue<string>(out var refId))
                {
                    yield return (refId, propName);
                }
                else
                {
                    foreach (var (nestedRef, subPath) in ExtractChildRefsFromVal(val))
                    {
                        var fullPath = string.IsNullOrEmpty(subPath) ? propName : $"{propName}.{subPath}";
                        yield return (nestedRef, fullPath);
                    }
                }
            }
        }

        foreach (var propName in ListRefs)
        {
            if (!props.TryGetPropertyValue(propName, out var val) || val is null)
            {
                continue;
            }

            if (ObjectArrayChildFields.TryGetValue(propName, out var itemChildFields) && val is JsonArray objArr)
            {
                for (var idx = 0; idx < objArr.Count; idx++)
                {
                    if (objArr[idx] is not JsonObject itemObj)
                    {
                        continue;
                    }

                    foreach (var field in itemChildFields)
                    {
                        if (itemObj.TryGetPropertyValue(field, out var cVal) && cVal is not null)
                        {
                            if (cVal is JsonValue sv && sv.TryGetValue<string>(out var refId))
                            {
                                yield return (refId, $"{propName}[{idx}].{field}");
                            }
                            else
                            {
                                foreach (var (nestedRef, subPath) in ExtractChildRefsFromVal(cVal))
                                {
                                    var fullPath = string.IsNullOrEmpty(subPath)
                                        ? $"{propName}[{idx}].{field}"
                                        : $"{propName}[{idx}].{field}.{subPath}";
                                    yield return (nestedRef, fullPath);
                                }
                            }
                        }
                    }
                }
            }
            else if (NestedObjectChildFields.TryGetValue(propName, out var objChildFields) && val is JsonObject nestedObj)
            {
                foreach (var field in objChildFields)
                {
                    if (nestedObj.TryGetPropertyValue(field, out var cVal) && cVal is not null)
                    {
                        if (cVal is JsonValue sv && sv.TryGetValue<string>(out var refId))
                        {
                            yield return (refId, $"{propName}.{field}");
                        }
                        else
                        {
                            foreach (var (nestedRef, subPath) in ExtractChildRefsFromVal(cVal))
                            {
                                var fullPath = string.IsNullOrEmpty(subPath)
                                    ? $"{propName}.{field}"
                                    : $"{propName}.{field}.{subPath}";
                                yield return (nestedRef, fullPath);
                            }
                        }
                    }
                }
            }
            else
            {
                foreach (var (refId, subPath) in ExtractChildRefsFromVal(val))
                {
                    string fullPath;
                    if (!string.IsNullOrEmpty(subPath))
                    {
                        fullPath = subPath.StartsWith('[')
                            ? $"{propName}{subPath}"
                            : $"{propName}.{subPath}";
                    }
                    else
                    {
                        fullPath = propName;
                    }

                    yield return (refId, fullPath);
                }
            }
        }
    }

    /// <summary>
    /// Extracts component reference IDs and relative sub-paths from an arbitrary JSON property value.
    /// </summary>
    public static IEnumerable<(string RefId, string SubPath)> ExtractChildRefsFromVal(
        JsonNode? val,
        string prefix = "")
    {
        if (val is JsonValue sv && sv.TryGetValue<string>(out var strVal))
        {
            yield return (strVal, prefix);
        }
        else if (val is JsonArray arr)
        {
            for (var idx = 0; idx < arr.Count; idx++)
            {
                var item = arr[idx];
                var itemPath = string.IsNullOrEmpty(prefix) ? $"[{idx}]" : $"{prefix}[{idx}]";
                if (item is JsonValue isv && isv.TryGetValue<string>(out var itemStr))
                {
                    yield return (itemStr, itemPath);
                }
                else if (item is JsonObject itemObj)
                {
                    foreach (var k in new[] { ChildKey, ComponentIdKey })
                    {
                        if (itemObj.TryGetPropertyValue(k, out var kv) &&
                            kv is JsonValue ksv &&
                            ksv.TryGetValue<string>(out var kStr))
                        {
                            yield return (kStr, $"{itemPath}.{k}");
                        }
                    }
                }
            }
        }
        else if (val is JsonObject obj)
        {
            foreach (var k in new[] { ComponentIdKey, ChildKey })
            {
                if (obj.TryGetPropertyValue(k, out var kv) &&
                    kv is JsonValue ksv &&
                    ksv.TryGetValue<string>(out var kStr))
                {
                    var sub = string.IsNullOrEmpty(prefix) ? k : $"{prefix}.{k}";
                    yield return (kStr, sub);
                }
            }

            if (obj.TryGetPropertyValue("explicitList", out var expList) && expList is JsonArray expArr)
            {
                for (var idx = 0; idx < expArr.Count; idx++)
                {
                    if (expArr[idx] is JsonValue esv && esv.TryGetValue<string>(out var eStr))
                    {
                        var sub = string.IsNullOrEmpty(prefix)
                            ? $"explicitList[{idx}]"
                            : $"{prefix}.explicitList[{idx}]";
                        yield return (eStr, sub);
                    }
                }
            }

            if (obj.TryGetPropertyValue("template", out var tmpl) &&
                tmpl is JsonObject tmplObj &&
                tmplObj.TryGetPropertyValue(ComponentIdKey, out var tmplComp) &&
                tmplComp is JsonValue tsv &&
                tsv.TryGetValue<string>(out var tStr))
            {
                var sub = string.IsNullOrEmpty(prefix)
                    ? $"template.{ComponentIdKey}"
                    : $"{prefix}.template.{ComponentIdKey}";
                yield return (tStr, sub);
            }
        }
    }

    /// <summary>
    /// Analyzes a component JSON schema to classify its child-reference properties.
    /// </summary>
    public static ComponentRefSpec AnalyzeChildRefSchema(JsonObject? schema)
    {
        var singleRefs = new HashSet<string>(StringComparer.Ordinal);
        var listRefs = new HashSet<string>(StringComparer.Ordinal);
        var objectArrayChildFields = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        var nestedObjectChildFields = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);

        if (schema is null)
        {
            return new ComponentRefSpec(singleRefs, listRefs, objectArrayChildFields, nestedObjectChildFields);
        }

        var props = ExtractSchemaProperties(schema);
        foreach (var (propName, propNode) in props)
        {
            if (propName is "id" or "component" || propNode is not JsonObject propSchema)
            {
                continue;
            }

            ClassifyProperty(
                propName,
                propSchema,
                singleRefs,
                listRefs,
                objectArrayChildFields,
                nestedObjectChildFields);
        }

        return new ComponentRefSpec(singleRefs, listRefs, objectArrayChildFields, nestedObjectChildFields);
    }

    /// <summary>
    /// Builds a lookup map of <see cref="ComponentRefSpec"/> instances for every component in <paramref name="catalog"/>.
    /// </summary>
    public static Dictionary<string, ComponentRefSpec> BuildComponentRefMap(A2uiCatalog catalog)
    {
        var result = new Dictionary<string, ComponentRefSpec>(StringComparer.Ordinal);
        var validationComponents = catalog.ValidationSchema["components"] as JsonObject;
        foreach (var (name, comp) in catalog.Components)
        {
            var compSchema = validationComponents?[name] as JsonObject ?? comp.Schema;
            result[name] = AnalyzeChildRefSchema(compSchema);
        }

        return result;
    }

    private static Dictionary<string, JsonNode?> ExtractSchemaProperties(JsonObject schema)
    {
        var props = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        if (schema["properties"] is JsonObject ownProps)
        {
            foreach (var kv in ownProps)
            {
                props[kv.Key] = kv.Value;
            }
        }

        foreach (var keyword in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (schema[keyword] is JsonArray subList)
            {
                foreach (var sub in subList)
                {
                    if (sub is JsonObject subObj)
                    {
                        foreach (var (k, v) in ExtractSchemaProperties(subObj))
                        {
                            props[k] = v;
                        }
                    }
                }
            }
        }

        return props;
    }

    private static bool SchemaHasRefEndingWith(JsonNode? node, params string[] suffixes)
    {
        if (node is not JsonObject obj)
        {
            return false;
        }

        if (obj["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refVal))
        {
            if (suffixes.Any(s => refVal.EndsWith(s, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        foreach (var keyword in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (obj[keyword] is JsonArray subList)
            {
                if (subList.Any(sub => SchemaHasRefEndingWith(sub, suffixes)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void ClassifyProperty(
        string propName,
        JsonObject propSchema,
        HashSet<string> singleRefs,
        HashSet<string> listRefs,
        Dictionary<string, IReadOnlySet<string>> objectArrayChildFields,
        Dictionary<string, IReadOnlySet<string>> nestedObjectChildFields)
    {
        if (SchemaHasRefEndingWith(propSchema, $"/{ComponentIdKey}", "/ComponentId", $"/{ChildKey}", "/Child"))
        {
            singleRefs.Add(propName);
            return;
        }

        if (SchemaHasRefEndingWith(propSchema, "/ChildList"))
        {
            listRefs.Add(propName);
            return;
        }

        var propType = propSchema["type"] is JsonValue tv && tv.TryGetValue<string>(out var ts) ? ts : null;
        if (propType == "array" || propSchema.ContainsKey("items"))
        {
            if (propSchema["items"] is JsonObject items)
            {
                if (SchemaHasRefEndingWith(items, [.. RefTailSuffixes]))
                {
                    listRefs.Add(propName);
                    return;
                }

                var itemProps = ExtractSchemaProperties(items);
                if (itemProps.Count > 0)
                {
                    var childFields = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var (subName, subNode) in itemProps)
                    {
                        if (SchemaHasRefEndingWith(subNode, [.. RefTailSuffixes]))
                        {
                            childFields.Add(subName);
                        }
                    }

                    if (childFields.Count > 0)
                    {
                        listRefs.Add(propName);
                        objectArrayChildFields[propName] = childFields;
                        return;
                    }
                }
            }
        }

        var nestedProps = ExtractSchemaProperties(propSchema);
        if (nestedProps.Count > 0)
        {
            var childFields = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (subName, subNode) in nestedProps)
            {
                if (SchemaHasRefEndingWith(subNode, [.. RefTailSuffixes]))
                {
                    childFields.Add(subName);
                }
                else if (subNode is JsonObject subObj &&
                         subObj["items"] is JsonObject subItems &&
                         SchemaHasRefEndingWith(subItems, [.. RefTailSuffixes]))
                {
                    childFields.Add(subName);
                }
            }

            if (childFields.Count > 0)
            {
                listRefs.Add(propName);
                nestedObjectChildFields[propName] = childFields;
                return;
            }
        }

        foreach (var keyword in new[] { "oneOf", "anyOf" })
        {
            if (propSchema[keyword] is JsonArray subList)
            {
                foreach (var sub in subList)
                {
                    if (sub is JsonObject subObj)
                    {
                        ClassifyProperty(
                            propName,
                            subObj,
                            singleRefs,
                            listRefs,
                            objectArrayChildFields,
                            nestedObjectChildFields);
                    }
                }
            }
        }
    }
}
