using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Diagnostics;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Schema;

public sealed class A2uiValidator(A2uiCatalog catalog)
{
    private const int MaxGlobalDepth = 50;
    private const int MaxFuncCallDepth = 5;
    private static readonly Regex RelaxedPathPattern =
        new("^(?:(?:/(?:[^~/]|~[01])*)*|(?:[^~/]|~[01])+(?:/(?:[^~/]|~[01])*)*)$", RegexOptions.Compiled);

    public A2uiVersion Version => catalog.Version;

    public void Validate(JsonNode node, string? rootId = null, ValidationConfig config = null!)
    {
        using var activity = A2uiDiagnostics.ActivitySource.StartActivity("a2ui.validate");
        activity?.SetTag("a2ui.catalog.id", catalog.CatalogId);
        activity?.SetTag("a2ui.version", Version.WireValue());

        try
        {
            // Default to Strict if no config provided (backward compatible)
            var effectiveConfig = config ?? ValidationConfig.Strict;

            var messages = node as JsonArray ?? new JsonArray(node.DeepClone());
            activity?.SetTag("a2ui.messages.count", messages.Count);
            var rootBySurface = CalculateRootIds(messages);

            // P2: Auto-detect incremental updates for v0.9+ only
            // Only applies when there's no createSurface message (surface must have been created earlier)
            // Does not apply to v0.8 which uses beginRendering/surfaceUpdate pattern
            var hasCreateSurface = HasCreateSurfaceMessage(messages);
            var effectiveAllowMissingRoot = !hasCreateSurface && Version != A2uiVersion.V08;

            foreach (var message in messages)
            {
                if (message is not JsonObject msg)
                {
                    continue;
                }

                ValidateMessageShape(msg);

                var (surfaceId, components) = ExtractComponentPayload(msg);
                if (components is not null)
                {
                    ValidateComponentRequiredFields(components);
                    var effectiveRoot = rootId ?? (surfaceId is not null && rootBySurface.TryGetValue(surfaceId, out var value) ? value : null);

                    // Use auto-detected allowMissingRoot when no explicit root specified
                    var shouldCheckStrictIntegrity = !effectiveAllowMissingRoot && effectiveConfig.StrictIntegrity;
                    ValidateComponentIntegrity(components, effectiveRoot, shouldCheckStrictIntegrity);
                    if (effectiveConfig.ValidateTopology)
                    {
                        ValidateTopology(components, effectiveRoot, shouldCheckStrictIntegrity);
                    }
                }

                if (effectiveConfig.ValidateRecursionAndPaths)
                {
                    ValidateRecursionAndPaths(msg, 0, 0);
                }
            }

            activity?.SetTag("a2ui.validation.valid", true);
        }
        catch (Exception ex)
        {
            activity?.SetTag("a2ui.validation.valid", false);
            A2uiDiagnostics.RecordError(activity, ex);
            throw;
        }
    }

    private void ValidateComponentRequiredFields(JsonArray components)
    {
        var catalogComponents = catalog.CatalogSchema?["components"] as JsonObject;
        if (catalogComponents is null)
            return;

        foreach (var comp in components.OfType<JsonObject>())
        {
            string? compType = null;
            JsonObject? compProps = null;

            var compVal = comp["component"];
            if (compVal is JsonValue sv && sv.TryGetValue<string>(out var typeStr))
            {
                // v0.9 flat style: type is a string, props are on the component object itself
                compType = typeStr;
                compProps = comp;
            }
            else if (compVal is JsonObject structured)
            {
                // v0.8 structured style: {TypeName: {props...}}
                foreach (var typeDef in structured)
                {
                    compType = typeDef.Key;
                    compProps = typeDef.Value as JsonObject;
                    break;
                }
            }

            if (compType is null || compProps is null)
                continue;

            if (catalogComponents[compType] is not JsonObject componentSchema)
            {
                // For v0.9: reject unknown component types (not registered in catalog).
                // This causes placeholder components (e.g., "loading_*" with type "Row") to fail
                // validation so they are suppressed when strictIntegrity=false.
                if (Version != A2uiVersion.V08)
                {
                    var compId = comp["id"]?.GetValue<string>() ?? "unknown";
                    throw new InvalidOperationException(
                        $"Unknown component type '{compType}' (id='{compId}').");
                }

                continue;
            }

            if (componentSchema["required"] is JsonArray required)
            {
                foreach (var reqNode in required)
                {
                    if (reqNode is not JsonValue reqVal || !reqVal.TryGetValue<string>(out var reqField))
                        continue;

                    if (!compProps.ContainsKey(reqField))
                    {
                        var compId = comp["id"]?.GetValue<string>() ?? "unknown";
                        throw new InvalidOperationException(
                            $"'{reqField}' is a required property (component '{compType}', id='{compId}').");
                    }
                }
            }

            if (componentSchema["properties"] is JsonObject schemaProperties)
            {
                foreach (var propDef in schemaProperties)
                {
                    if (compProps[propDef.Key] is null)
                    {
                        continue;
                    }

                    var expectedType = propDef.Value?["type"]?.GetValue<string>();
                    if (string.IsNullOrWhiteSpace(expectedType))
                    {
                        continue;
                    }

                    if (!IsValidType(compProps[propDef.Key]!, expectedType!))
                    {
                        throw new InvalidOperationException($"'{compProps[propDef.Key]}' is not of type '{expectedType}'.");
                    }
                }
            }
        }
    }

    private static bool IsValidType(JsonNode node, string expectedType) =>
        expectedType switch
        {
            "string" => node is JsonValue v && v.TryGetValue<string>(out _),
            "number" => node is JsonValue v && (v.TryGetValue<double>(out _) || v.TryGetValue<decimal>(out _) || v.TryGetValue<long>(out _)),
            "integer" => node is JsonValue v && v.TryGetValue<long>(out _),
            "boolean" => node is JsonValue v && v.TryGetValue<bool>(out _),
            "object" => node is JsonObject,
            "array" => node is JsonArray,
            _ => true,
        };

    private void ValidateMessageShape(JsonObject message)
    {
        var keys = message.Select(k => k.Key).ToList();
        if (Version == A2uiVersion.V08)
        {
            var known = new[] { "beginRendering", "surfaceUpdate", "dataModelUpdate", "deleteSurface" };
            if (!known.Any(k => message[k] is JsonObject))
            {
                throw new InvalidOperationException($"Unknown message type with keys [{string.Join(", ", keys)}].");
            }

            if (catalog.ServerToClientSchema["properties"] is JsonObject properties)
            {
                foreach (var bodyKey in known)
                {
                    if (message[bodyKey] is JsonObject body && properties[bodyKey] is JsonObject bodySchema)
                    {
                        ValidateBodyRequiredAndTypes(body, bodySchema, bodyKey);
                    }
                }
            }
        }
        else
        {
            var known = new[] { "createSurface", "updateComponents", "updateDataModel", "deleteSurface" };
            if (!known.Any(k => message[k] is JsonObject))
            {
                throw new InvalidOperationException($"Unknown message type with keys [{string.Join(", ", keys)}].");
            }

            var version = message["version"]?.GetValue<string>();
            if (!string.Equals(version, "v0.9", StringComparison.Ordinal) &&
                !string.Equals(version, "v1.0", StringComparison.Ordinal) &&
                !string.Equals(version, "1.0", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("messages.0.version: Input should be 'v0.9', 'v1.0', or '1.0'.");
            }

            // Validate required fields for v0.9/v1_0 message bodies using the s2c schema
            ValidateV09MessageBodyRequiredFields(message);
        }
    }

    private void ValidateV09MessageBodyRequiredFields(JsonObject message)
    {
        var defs = catalog.ServerToClientSchema?["$defs"] as JsonObject;
        if (defs is null)
            return;

        // Map from body key to the $defs entry name
        var bodyKeyToDefName = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["createSurface"] = "CreateSurfaceMessage",
            ["updateComponents"] = "UpdateComponentsMessage",
            ["updateDataModel"] = "UpdateDataModelMessage",
            ["deleteSurface"] = "DeleteSurfaceMessage",
        };

        foreach (var (bodyKey, defName) in bodyKeyToDefName)
        {
            if (message[bodyKey] is not JsonObject body)
                continue;

            // Find required fields for this body type in the schema
            var msgDef = defs[defName] as JsonObject ?? FindDefByBodyKey(defs, bodyKey);
            if (msgDef is null)
                continue;

            var bodySchema = msgDef["properties"]?[bodyKey] as JsonObject;
            var bodyRequired = bodySchema?["required"] as JsonArray;
            if (bodyRequired is null)
                continue;

            foreach (var reqNode in bodyRequired)
            {
                if (reqNode is not JsonValue reqVal || !reqVal.TryGetValue<string>(out var reqField))
                    continue;

                if (!body.ContainsKey(reqField))
                {
                    throw new InvalidOperationException(
                        $"'{reqField}' is a required property in '{bodyKey}'.");
                }
            }

            ValidateBodyRequiredAndTypes(body, bodySchema, bodyKey);
        }

        // v1.0-specific: updateDataModel.value is required (not optional) for explicit null deletion semantics
        if (Version == A2uiVersion.V10 && message["updateDataModel"] is JsonObject um)
        {
            if (!um.ContainsKey("value"))
            {
                throw new A2uiValidationError(
                    "'value' is a required property in 'updateDataModel' for v1.0.");
            }
        }
    }

    private static void ValidateBodyRequiredAndTypes(JsonObject body, JsonObject? bodySchema, string bodyKey)
    {
        if (bodySchema is null)
        {
            return;
        }

        if (bodySchema["required"] is JsonArray required)
        {
            foreach (var reqNode in required)
            {
                if (reqNode is not JsonValue reqVal || !reqVal.TryGetValue<string>(out var reqField))
                {
                    continue;
                }

                if (!body.ContainsKey(reqField))
                {
                    throw new InvalidOperationException(
                        $"'{reqField}' is a required property in '{bodyKey}'.");
                }
            }
        }

        if (bodySchema["properties"] is not JsonObject properties)
        {
            return;
        }

        foreach (var kv in properties)
        {
            if (body[kv.Key] is null)
            {
                continue;
            }

            var expectedType = kv.Value?["type"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(expectedType))
            {
                continue;
            }

            var node = body[kv.Key]!;
            var valid = expectedType switch
            {
                "string" => node is JsonValue v && v.TryGetValue<string>(out _),
                "number" => node is JsonValue v && (v.TryGetValue<double>(out _) || v.TryGetValue<decimal>(out _) || v.TryGetValue<long>(out _)),
                "integer" => node is JsonValue v && v.TryGetValue<long>(out _),
                "boolean" => node is JsonValue v && v.TryGetValue<bool>(out _),
                "object" => node is JsonObject,
                "array" => node is JsonArray,
                _ => true,
            };

            if (!valid)
            {
                throw new InvalidOperationException($"'{body[kv.Key]}' is not of type '{expectedType}'.");
            }
        }
    }

    private static JsonObject? FindDefByBodyKey(JsonObject defs, string bodyKey)
    {
        foreach (var kv in defs)
        {
            if (kv.Value is JsonObject def &&
                def["properties"]?[bodyKey] is JsonObject)
            {
                return def;
            }
        }

        return null;
    }

    private static Dictionary<string, string> CalculateRootIds(JsonArray messages)
    {
        var roots = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var message in messages.OfType<JsonObject>())
        {
            if (message["beginRendering"] is JsonObject begin &&
                begin[A2uiConstants.SurfaceIdKey]?.GetValue<string>() is { } sid)
            {
                roots.TryAdd(sid, begin["root"]?.GetValue<string>() ?? "root");
            }

            if (message["createSurface"] is JsonObject create &&
                create[A2uiConstants.SurfaceIdKey]?.GetValue<string>() is { } createSid)
            {
                roots.TryAdd(createSid, "root");
            }
        }

        return roots;
    }

    private static bool HasCreateSurfaceMessage(JsonArray messages)
    {
        foreach (var message in messages.OfType<JsonObject>())
        {
            if (message["createSurface"] is JsonObject)
                return true;
        }
        return false;
    }

    private static (string? SurfaceId, JsonArray? Components) ExtractComponentPayload(JsonObject message)
    {
        if (message["surfaceUpdate"] is JsonObject su)
        {
            return (su[A2uiConstants.SurfaceIdKey]?.GetValue<string>(), su[A2uiConstants.CatalogComponentsKey] as JsonArray);
        }

        if (message["updateComponents"] is JsonObject uc)
        {
            return (uc[A2uiConstants.SurfaceIdKey]?.GetValue<string>(), uc[A2uiConstants.CatalogComponentsKey] as JsonArray);
        }

        if (message["createSurface"] is JsonObject cs && cs[A2uiConstants.CatalogComponentsKey] is JsonArray csComponents)
        {
            return (cs[A2uiConstants.SurfaceIdKey]?.GetValue<string>(), csComponents);
        }

        return (null, null);
    }

    private void ValidateComponentIntegrity(JsonArray components, string? rootId, bool strictIntegrity)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comp in components.OfType<JsonObject>())
        {
            var id = comp["id"]?.GetValue<string>();
            if (id is null)
            {
                continue;
            }

            if (!ids.Add(id))
            {
                throw new InvalidOperationException($"Duplicate component ID: {id}");
            }
        }

        if (strictIntegrity && rootId is not null && !ids.Contains(rootId))
        {
            throw new InvalidOperationException($"Missing root component: No component has id='{rootId}'.");
        }

        if (!strictIntegrity || rootId is null)
        {
            return;
        }

        foreach (var comp in components.OfType<JsonObject>())
        {
            var compId = comp["id"]?.GetValue<string>() ?? "";
            foreach (var (refId, field) in GetComponentReferences(comp))
            {
                if (!ids.Contains(refId))
                {
                    throw new InvalidOperationException($"Component '{compId}' references non-existent component '{refId}' in field '{field}'.");
                }
            }
        }
    }

    private void ValidateTopology(JsonArray components, string? rootId, bool strictIntegrity)
    {
        var adjacency = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var comp in components.OfType<JsonObject>())
        {
            var id = comp["id"]?.GetValue<string>();
            if (id is null)
            {
                continue;
            }

            var neighbors = adjacency.TryGetValue(id, out var existing) ? existing : (adjacency[id] = []);
            foreach (var (refId, fieldName) in GetComponentReferences(comp))
            {
                if (refId == id)
                {
                    throw new InvalidOperationException($"Self-reference detected: Component '{id}' references itself in field '{fieldName}'.");
                }

                neighbors.Add(refId);
            }
        }

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var stack = new HashSet<string>(StringComparer.Ordinal);

        void Dfs(string id, int depth)
        {
            if (depth > MaxGlobalDepth)
            {
                throw new InvalidOperationException($"Global recursion limit exceeded: logical depth > {MaxGlobalDepth}.");
            }

            visited.Add(id);
            stack.Add(id);
            if (adjacency.TryGetValue(id, out var next))
            {
                foreach (var neighbor in next)
                {
                    if (!visited.Contains(neighbor))
                    {
                        Dfs(neighbor, depth + 1);
                    }
                    else if (stack.Contains(neighbor))
                    {
                        var cycleNodes = stack.SkipWhile(x => x != neighbor).ToList();
                        cycleNodes.Add(neighbor);
                        var cycleStr = string.Join(" -> ", cycleNodes);
                        throw new InvalidOperationException($"Circular reference detected involving component '{neighbor}' (cycle: {cycleStr}).");
                    }
                }
            }

            stack.Remove(id);
        }

        if (rootId is not null && adjacency.ContainsKey(rootId))
        {
            Dfs(rootId, 0);
            if (strictIntegrity)
            {
                var orphans = adjacency.Keys.Except(visited, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
                if (orphans.Count > 0)
                {
                    throw new InvalidOperationException($"Component '{orphans[0]}' is not reachable from '{rootId}'.");
                }
            }
        }
        else if (rootId is null)
        {
            foreach (var id in adjacency.Keys.Order(StringComparer.Ordinal))
            {
                if (!visited.Contains(id))
                {
                    Dfs(id, 0);
                }
            }
        }
    }

    private IEnumerable<(string RefId, string Field)> GetComponentReferences(JsonObject component)
    {
        var comp = component["component"];
        if (comp is JsonValue value && value.TryGetValue<string>(out var compName))
        {
            var (schemaSingleRefs, schemaListRefs) = GetSchemaChildSlots(compName);
            foreach (var kv in component)
            {
                if (kv.Key is "id" or "component")
                {
                    continue;
                }

                foreach (var tuple in EnumerateRefs(kv.Value, kv.Key, schemaSingleRefs, schemaListRefs))
                {
                    yield return tuple;
                }
            }
        }
        else if (comp is JsonObject structured)
        {
            foreach (var typeDef in structured)
            {
                if (typeDef.Value is JsonObject props)
                {
                    var (schemaSingleRefs, schemaListRefs) = GetSchemaChildSlots(typeDef.Key);
                    foreach (var kv in props)
                    {
                        foreach (var tuple in EnumerateRefs(kv.Value, kv.Key, schemaSingleRefs, schemaListRefs))
                        {
                            yield return tuple;
                        }
                    }
                }
            }
        }
    }

    private (HashSet<string>? SingleRefs, HashSet<string>? ListRefs) GetSchemaChildSlots(string componentName)
    {
        if (catalog.CatalogSchema?["components"] is not JsonObject catalogComponents ||
            catalogComponents[componentName] is not JsonObject compSchema)
        {
            return (null, null);
        }

        HashSet<string>? singleRefs = null;
        HashSet<string>? listRefs = null;

        void CollectFromProps(JsonObject? props)
        {
            if (props is null) return;
            foreach (var kv in props)
            {
                if (kv.Value is not JsonObject propSchema) continue;
                var refStr = propSchema["$ref"]?.GetValue<string>();
                if (string.IsNullOrEmpty(refStr)) continue;
                if (refStr.EndsWith("/ComponentId", StringComparison.Ordinal))
                {
                    singleRefs ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    singleRefs.Add(kv.Key);
                }
                else if (refStr.EndsWith("/ChildList", StringComparison.Ordinal))
                {
                    listRefs ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    listRefs.Add(kv.Key);
                }
            }
        }

        CollectFromProps(compSchema["properties"] as JsonObject);
        if (compSchema["allOf"] is JsonArray allOf)
        {
            foreach (var branch in allOf.OfType<JsonObject>())
            {
                CollectFromProps(branch["properties"] as JsonObject);
            }
        }

        return (singleRefs, listRefs);
    }

    private static IEnumerable<(string RefId, string Field)> EnumerateRefs(
        JsonNode? value,
        string fieldName,
        HashSet<string>? extraSingleRefs = null,
        HashSet<string>? extraListRefs = null)
    {
        var singleRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "child", "contentChild", "entryPointChild", "detail", "summary", "root", "componentId", "trigger", "content",
        };
        var listRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "children", "explicitList", "template", "tabs",
        };

        var isSingleRef = singleRefs.Contains(fieldName) || (extraSingleRefs?.Contains(fieldName) ?? false);
        var isListRef = listRefs.Contains(fieldName) || (extraListRefs?.Contains(fieldName) ?? false);

        if (value is JsonValue primitive && primitive.TryGetValue<string>(out var refId))
        {
            if (isSingleRef)
            {
                yield return (refId, fieldName);
            }
        }
        else if (value is JsonArray array)
        {
            foreach (var item in array)
            {
                if (isListRef && item is JsonValue idValue && idValue.TryGetValue<string>(out var id))
                {
                    yield return (id, fieldName);
                }
                else if (item is JsonObject itemObj)
                {
                    foreach (var nested in EnumerateRefs(itemObj, fieldName))
                    {
                        yield return nested;
                    }
                }
            }
        }
        else if (value is JsonObject obj)
        {
            if (obj["componentId"]?.GetValue<string>() is { } componentId)
            {
                yield return (componentId, $"{fieldName}.componentId");
            }

            if (obj["child"]?.GetValue<string>() is { } child)
            {
                yield return (child, $"{fieldName}.child");
            }

            if (obj["explicitList"] is JsonArray explicitList)
            {
                foreach (var item in explicitList)
                {
                    if (item is JsonValue idValue && idValue.TryGetValue<string>(out var id))
                    {
                        yield return (id, $"{fieldName}.explicitList");
                    }
                }
            }

            if (obj["template"] is JsonObject template &&
                template["componentId"]?.GetValue<string>() is { } templateId)
            {
                yield return (templateId, $"{fieldName}.template.componentId");
            }

            foreach (var kv in obj)
            {
                if (kv.Key is "componentId" or "child" or "explicitList" or "template")
                {
                    continue;
                }

                foreach (var nested in EnumerateRefs(kv.Value, kv.Key))
                {
                    yield return nested;
                }
            }
        }
    }

    private static void ValidateRecursionAndPaths(JsonNode? node, int globalDepth, int funcDepth)
    {
        if (globalDepth > MaxGlobalDepth)
        {
            throw new InvalidOperationException($"Global recursion limit exceeded: Depth > {MaxGlobalDepth}.");
        }

        switch (node)
        {
            case JsonArray array:
                foreach (var item in array)
                {
                    ValidateRecursionAndPaths(item, globalDepth + 1, funcDepth);
                }

                return;
            case JsonObject obj:
                if (obj["path"]?.GetValue<string>() is { } path && !RelaxedPathPattern.IsMatch(path))
                {
                    throw new InvalidOperationException($"Invalid path syntax: '{path}'.");
                }

                var isFunctionCall = obj.ContainsKey("call") && obj.ContainsKey("args");
                if (isFunctionCall)
                {
                    if (funcDepth >= MaxFuncCallDepth)
                    {
                        throw new InvalidOperationException($"Recursion limit exceeded: functionCall depth > {MaxFuncCallDepth}.");
                    }

                    foreach (var kv in obj)
                    {
                        var nextFuncDepth = kv.Key == "args" ? funcDepth + 1 : funcDepth;
                        ValidateRecursionAndPaths(kv.Value, globalDepth + 1, nextFuncDepth);
                    }

                    return;
                }

                foreach (var kv in obj)
                {
                    ValidateRecursionAndPaths(kv.Value, globalDepth + 1, funcDepth);
                }

                return;
        }
    }
}
