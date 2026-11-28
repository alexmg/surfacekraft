using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;

namespace A2ui.AgentSdk.Schema;

/// <summary>
/// Static helpers for component topology analysis used by the streaming parser and validator.
/// </summary>
public static class ComponentTopologyHelpers
{
    // A2UI reference fields used as fallback heuristics when a component is not in the ref_fields_map.
    private static readonly HashSet<string> HeuristicSingleRefs = new(StringComparer.Ordinal)
    {
        "child", "contentChild", "entryPointChild", "detail", "summary", "root",
    };

    private static readonly HashSet<string> HeuristicListRefs = new(StringComparer.Ordinal)
    {
        "children", "explicitList", "template",
    };

    /// <summary>
    /// Analyzes the topology of a component tree, returning all reachable component IDs.
    /// Throws on self-references, circular references, and (optionally) orphans.
    /// </summary>
    public static HashSet<string> AnalyzeTopology(
        string? rootId,
        IReadOnlyList<JsonObject> components,
        IReadOnlyDictionary<string, (HashSet<string> Single, HashSet<string> List)> refFieldsMap,
        bool raiseOnOrphans = false)
    {
        var adjList = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var allIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var comp in components)
        {
            var compId = comp["id"]?.GetValue<string>();
            if (compId is null) continue;
            allIds.Add(compId);
            if (!adjList.ContainsKey(compId))
                adjList[compId] = [];

            foreach (var (refId, fieldName) in GetComponentReferences(comp, refFieldsMap))
            {
                if (refId == compId)
                    throw new InvalidOperationException(
                        $"Self-reference detected: Component '{compId}' references itself in field '{fieldName}'");
                adjList[compId].Add(refId);
            }
        }

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var stack = new HashSet<string>(StringComparer.Ordinal);

        void Dfs(string nodeId, int depth)
        {
            if (depth > 50)
                throw new InvalidOperationException($"Global recursion limit exceeded: logical depth > 50");

            visited.Add(nodeId);
            stack.Add(nodeId);

            foreach (var neighbor in adjList.GetValueOrDefault(nodeId, []))
            {
                if (!visited.Contains(neighbor))
                    Dfs(neighbor, depth + 1);
                else if (stack.Contains(neighbor))
                {
                    var cycleNodes = stack.SkipWhile(id => id != neighbor).ToList();
                    cycleNodes.Add(neighbor);
                    var cycleStr = string.Join(" -> ", cycleNodes);
                    throw new InvalidOperationException(
                        $"Circular reference detected involving component '{neighbor}' (cycle: {cycleStr})");
                }
            }

            stack.Remove(nodeId);
        }

        if (rootId is not null)
        {
            if (allIds.Contains(rootId))
                Dfs(rootId, 0);

            if (raiseOnOrphans)
            {
                var orphans = allIds.Except(visited).Order(StringComparer.Ordinal).ToList();
                if (orphans.Count > 0)
                    throw new InvalidOperationException(
                        $"Component '{orphans[0]}' is not reachable from '{rootId}'");
            }
        }
        else
        {
            foreach (var nodeId in allIds.Order(StringComparer.Ordinal))
            {
                if (!visited.Contains(nodeId))
                    Dfs(nodeId, 0);
            }
        }

        return visited;
    }

    /// <summary>
    /// Extracts reference field metadata from the catalog schema.
    /// Returns a map: { componentType -> (singleRefFields, listRefFields) }
    /// </summary>
    public static IReadOnlyDictionary<string, (HashSet<string> Single, HashSet<string> List)>
        ExtractComponentRefFields(A2uiCatalog catalog)
    {
        var refMap = new Dictionary<string, (HashSet<string> Single, HashSet<string> List)>(StringComparer.Ordinal);

        var allComponents = GetAllComponents(catalog);

        foreach (var kv in allComponents)
        {
            var compName = kv.Key;
            var compSchema = kv.Value as JsonObject;
            if (compSchema is null) continue;

            var singleRefs = new HashSet<string>(StringComparer.Ordinal);
            var listRefs = new HashSet<string>(StringComparer.Ordinal);

            ExtractRefFieldsFromSchema(compSchema, singleRefs, listRefs);

            if (singleRefs.Count > 0 || listRefs.Count > 0)
                refMap[compName] = (singleRefs, listRefs);
        }

        return refMap;
    }

    /// <summary>
    /// Extracts required field metadata from the catalog schema.
    /// Returns a map: { componentType -> set_of_required_fields }
    /// </summary>
    public static IReadOnlyDictionary<string, HashSet<string>> ExtractComponentRequiredFields(A2uiCatalog catalog)
    {
        var reqMap = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var allComponents = GetAllComponents(catalog);

        foreach (var kv in allComponents)
        {
            var compName = kv.Key;
            var compSchema = kv.Value as JsonObject;
            if (compSchema is null) continue;

            var required = new HashSet<string>(StringComparer.Ordinal);
            ExtractRequiredFieldsFromSchema(compSchema, required);

            if (required.Count > 0)
                reqMap[compName] = required;
        }

        return reqMap;
    }

    /// <summary>
    /// Yields all referenced component IDs from a component object.
    /// </summary>
    public static IEnumerable<(string RefId, string FieldName)> GetComponentReferences(
        JsonObject component,
        IReadOnlyDictionary<string, (HashSet<string> Single, HashSet<string> List)> refFieldsMap)
    {
        var compVal = component["component"];
        if (compVal is JsonValue strVal && strVal.TryGetValue<string>(out var compType))
        {
            // v0.9 flat style
            foreach (var tuple in GetRefsRecursively(compType, component, refFieldsMap))
                yield return tuple;
        }
        else if (compVal is JsonObject structuredComp)
        {
            // v0.8 structured style
            foreach (var typeDef in structuredComp)
            {
                if (typeDef.Value is JsonObject cProps)
                    foreach (var tuple in GetRefsRecursively(typeDef.Key, cProps, refFieldsMap))
                        yield return tuple;
            }
        }
    }

    /// <summary>
    /// Recursively enumerates references within a component's properties.
    /// </summary>
    public static IEnumerable<(string RefId, string FieldName)> GetRefsRecursively(
        string compType,
        JsonObject props,
        IReadOnlyDictionary<string, (HashSet<string> Single, HashSet<string> List)> refFieldsMap)
    {
        refFieldsMap.TryGetValue(compType, out var refFields);
        var singleRefs = refFields.Single ?? new HashSet<string>();
        var listRefs = refFields.List ?? new HashSet<string>();

        foreach (var kv in props)
        {
            var key = kv.Key;
            var value = kv.Value;

            if (key is "id" or "component") continue;

            var isSingleRef = singleRefs.Contains(key) || HeuristicSingleRefs.Contains(key);
            var isListRef = listRefs.Contains(key) || HeuristicListRefs.Contains(key);

            if (isSingleRef)
            {
                if (value is JsonValue sv && sv.TryGetValue<string>(out var refId))
                    yield return (refId, key);
                else if (value is JsonObject objVal && objVal["componentId"]?.GetValue<string>() is { } cid)
                    yield return (cid, $"{key}.componentId");
            }
            else if (isListRef)
            {
                if (value is JsonArray arr)
                {
                    foreach (var item in arr)
                    {
                        if (item is JsonValue iv && iv.TryGetValue<string>(out var itemId))
                            yield return (itemId, key);
                    }
                }
                else if (value is JsonObject childObj)
                {
                    if (childObj["explicitList"] is JsonArray explicitList)
                    {
                        foreach (var item in explicitList)
                        {
                            if (item is JsonValue iv && iv.TryGetValue<string>(out var itemId))
                                yield return (itemId, $"{key}.explicitList");
                        }
                    }
                    else if (childObj["template"] is JsonObject tmpl &&
                             tmpl["componentId"]?.GetValue<string>() is { } tmplId)
                        yield return (tmplId, $"{key}.template.componentId");
                    else if (childObj["componentId"]?.GetValue<string>() is { } cid2)
                        yield return (cid2, $"{key}.componentId");
                }
            }

            // Special handling for arrays with nested child references
            if (value is JsonArray nestedArr && !isListRef)
            {
                for (var i = 0; i < nestedArr.Count; i++)
                {
                    if (nestedArr[i] is JsonObject itemObj &&
                        itemObj["child"]?.GetValue<string>() is { } childId)
                        yield return (childId, $"{key}[{i}].child");
                }
            }
        }
    }

    private static IEnumerable<KeyValuePair<string, JsonNode?>> GetAllComponents(A2uiCatalog catalog)
    {
        // For both v0.8 and v0.9, components are in catalogSchema["components"]
        if (catalog.CatalogSchema["components"] is JsonObject components)
            return components;

        return [];
    }

    private static bool IsComponentIdRef(JsonNode? schema)
    {
        if (schema is not JsonObject obj) return false;

        var refStr = obj["$ref"]?.GetValue<string>();
        if (refStr is not null && (refStr.EndsWith("ComponentId", StringComparison.Ordinal) ||
                                   refStr.EndsWith("child", StringComparison.Ordinal) ||
                                   refStr.Contains("/child", StringComparison.Ordinal)))
            return true;

        if (obj["type"]?.GetValue<string>() == "string" &&
            obj["title"]?.GetValue<string>() == "ComponentId")
            return true;

        foreach (var combiner in new[] { "oneOf", "anyOf", "allOf" })
        {
            if (obj[combiner] is JsonArray arr)
            {
                if (arr.Any(item => IsComponentIdRef(item)))
                    return true;
            }
        }

        return false;
    }

    private static bool IsChildListRef(JsonNode? schema)
    {
        if (schema is not JsonObject obj) return false;

        var refStr = obj["$ref"]?.GetValue<string>();
        if (refStr is not null && (refStr.EndsWith("ChildList", StringComparison.Ordinal) ||
                                   refStr.EndsWith("children", StringComparison.Ordinal) ||
                                   refStr.Contains("/children", StringComparison.Ordinal)))
            return true;

        if (obj["type"]?.GetValue<string>() == "object")
        {
            var props = obj["properties"] as JsonObject;
            if (props is not null &&
                (props.ContainsKey("explicitList") || props.ContainsKey("template") || props.ContainsKey("componentId")))
                return true;
        }

        if (obj["type"]?.GetValue<string>() == "array")
        {
            if (IsComponentIdRef(obj["items"]))
                return true;
        }

        foreach (var combiner in new[] { "oneOf", "anyOf", "allOf" })
        {
            if (obj[combiner] is JsonArray arr)
            {
                if (arr.Any(item => IsChildListRef(item)))
                    return true;
            }
        }

        return false;
    }

    private static void ExtractRefFieldsFromSchema(JsonObject schema, HashSet<string> singleRefs, HashSet<string> listRefs)
    {
        var props = schema["properties"] as JsonObject;
        if (props is not null)
        {
            foreach (var kv in props)
            {
                if (IsComponentIdRef(kv.Value) ||
                    kv.Key is "child" or "contentChild" or "entryPointChild")
                    singleRefs.Add(kv.Key);
                else if (IsChildListRef(kv.Value) || kv.Key == "children")
                    listRefs.Add(kv.Key);
            }
        }

        foreach (var combiner in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (schema[combiner] is JsonArray arr)
            {
                foreach (var item in arr.OfType<JsonObject>())
                    ExtractRefFieldsFromSchema(item, singleRefs, listRefs);
            }
        }
    }

    private static void ExtractRequiredFieldsFromSchema(JsonObject schema, HashSet<string> required)
    {
        if (schema["required"] is JsonArray reqArr)
        {
            foreach (var item in reqArr)
            {
                var field = item?.GetValue<string>();
                if (field is not null && field != "component")
                    required.Add(field);
            }
        }

        foreach (var combiner in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (schema[combiner] is JsonArray arr)
            {
                foreach (var item in arr.OfType<JsonObject>())
                    ExtractRequiredFieldsFromSchema(item, required);
            }
        }
    }
}
