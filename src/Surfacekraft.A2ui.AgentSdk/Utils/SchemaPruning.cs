using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Pruning helpers for protocol schemas (<c>agent_to_renderer</c> and <c>common_types</c>).
/// </summary>
public static class SchemaPruning
{
    /// <summary>Property name for the v1.0 <c>callRendererFunction</c> message payload.</summary>
    public const string CallRendererFunctionProperty = "callRendererFunction";
    /// <summary>Definition name for the v1.0 <c>CallRendererFunctionMessage</c> schema entry.</summary>
    public const string CallRendererFunctionDef = "CallRendererFunctionMessage";
    private const string DefsRefPrefix = "#/$defs/";
    private const string PropertiesRefPrefix = "#/properties/";

    /// <summary>Loads the bundled agent-to-renderer JSON schema for <paramref name="protocolVersion"/>.</summary>
    public static JsonObject LoadAgentToRendererSchema(string protocolVersion)
    {
        var ver = A2uiVersionExtensions.ToProtocolVersion(protocolVersion);
        try
        {
            return SchemaResourceLoader.LoadFromBundledResource(ver.Value(), ver.ServerToClientSchemaFile());
        }
        catch (Exception ex) when (ex is not A2uiError)
        {
            throw new A2uiCatalogError($"Unknown protocol version '{protocolVersion}'.", innerException: ex);
        }
    }

    /// <summary>Loads the bundled <c>common_types.json</c> schema for <paramref name="protocolVersion"/>, or <c>null</c> if none exists.</summary>
    public static JsonObject? LoadCommonTypesSchema(string protocolVersion)
    {
        var ver = A2uiVersionExtensions.ToProtocolVersion(protocolVersion);
        var commonFile = ver.CommonTypesSchemaFile();
        if (commonFile is null)
        {
            return null;
        }

        try
        {
            return SchemaResourceLoader.LoadFromBundledResource(ver.Value(), commonFile);
        }
        catch (Exception ex) when (ex is not A2uiError)
        {
            throw new A2uiCatalogError($"Unknown protocol version '{protocolVersion}'.", innerException: ex);
        }
    }

    /// <summary>Prunes an agent-to-renderer schema to retain only definitions reachable from <paramref name="allowedMessages"/>.</summary>
    public static JsonObject PruneMessagesSchema(
        JsonObject a2rSchema,
        string protocolVersion,
        IEnumerable<string> allowedMessages)
    {
        ArgumentNullException.ThrowIfNull(a2rSchema);
        ArgumentNullException.ThrowIfNull(allowedMessages);

        var allowed = allowedMessages.ToHashSet(StringComparer.Ordinal);
        var pruned = (JsonObject)a2rSchema.DeepClone();
        var ver = A2uiVersionExtensions.ToProtocolVersion(protocolVersion);

        if (ver == A2uiVersion.V08)
        {
            if (pruned["properties"] is JsonObject props)
            {
                pruned["properties"] = ReachableDefs(props, allowed, PropertiesRefPrefix);
            }

            return pruned;
        }

        var defs = pruned["$defs"] as JsonObject;
        var allowedDefs = new HashSet<string>(allowed, StringComparer.Ordinal);
        if (defs is not null)
        {
            foreach (var (defName, defVal) in defs)
            {
                if (defVal is JsonObject defObj &&
                    defObj["properties"] is JsonObject defProps &&
                    defProps.Any(kv => allowedDefs.Contains(kv.Key)))
                {
                    allowedDefs.Add(defName);
                }
            }
        }

        if (pruned["oneOf"] is JsonArray oneOf)
        {
            var newOneOf = new JsonArray();
            foreach (var item in oneOf)
            {
                if (item is JsonObject itemObj &&
                    itemObj["$ref"] is JsonValue rv &&
                    rv.TryGetValue<string>(out var refStr) &&
                    refStr.StartsWith(DefsRefPrefix, StringComparison.Ordinal) &&
                    allowedDefs.Contains(refStr[DefsRefPrefix.Length..]))
                {
                    newOneOf.Add(itemObj.DeepClone());
                }
            }

            pruned["oneOf"] = newOneOf;
        }

        if (defs is not null)
        {
            pruned["$defs"] = ReachableDefs(defs, allowedDefs, DefsRefPrefix);
        }

        return pruned;
    }

    /// <summary>Prunes <c>callRendererFunction</c> from <paramref name="messagesSchema"/> when no agent-callable functions are enabled.</summary>
    public static JsonObject PruneMessagesSchema(
        JsonObject messagesSchema,
        AgentCallableFunctions? agentConnectedFunctions,
        IReadOnlyList<A2uiCatalog> catalogs)
    {
        var pruned = (JsonObject)messagesSchema.DeepClone();
        if (HasAnyAgentCallableFunction(agentConnectedFunctions, catalogs))
        {
            return pruned;
        }

        if (pruned["properties"] is JsonObject props)
        {
            props.Remove(CallRendererFunctionProperty);
        }

        if (pruned["$defs"] is JsonObject defs)
        {
            defs.Remove(CallRendererFunctionDef);
        }

        if (pruned["oneOf"] is JsonArray oneOf)
        {
            for (var i = oneOf.Count - 1; i >= 0; i--)
            {
                if (oneOf[i] is JsonObject entry && ReferencesCallRendererFunction(entry))
                {
                    oneOf.RemoveAt(i);
                }
            }
        }

        return pruned;
    }

    /// <summary>Prunes <paramref name="commonTypesSchema"/> to definitions transitively referenced by <paramref name="referencingSchemas"/>.</summary>
    public static JsonObject PruneCommonTypesSchema(
        JsonObject? commonTypesSchema,
        params JsonObject[] referencingSchemas)
    {
        if (commonTypesSchema is null || commonTypesSchema.Count == 0)
        {
            return new JsonObject();
        }

        var pruned = (JsonObject)commonTypesSchema.DeepClone();
        if (pruned["$defs"] is not JsonObject defs)
        {
            return pruned;
        }

        var roots = new HashSet<string>(StringComparer.Ordinal);
        foreach (var schema in referencingSchemas)
        {
            foreach (var r in CollectRefs(schema))
            {
                if (r.Contains("common_types.json#/$defs/", StringComparison.Ordinal) ||
                    r.StartsWith(DefsRefPrefix, StringComparison.Ordinal))
                {
                    var idx = r.LastIndexOf(DefsRefPrefix, StringComparison.Ordinal);
                    if (idx >= 0)
                    {
                        roots.Add(r[(idx + DefsRefPrefix.Length)..]);
                    }
                }
            }
        }

        pruned["$defs"] = ReachableDefs(defs, roots, DefsRefPrefix);
        return pruned;
    }

    /// <summary>Prunes <paramref name="commonTypesSchema"/> to definitions referenced by <paramref name="catalogs"/>.</summary>
    public static JsonObject PruneCommonTypesSchema(
        JsonObject commonTypesSchema,
        IReadOnlyList<A2uiCatalog> catalogs)
    {
        return PruneCommonTypesSchema(
            commonTypesSchema,
            catalogs.Select(c => c.ToJson()).ToArray());
    }

    /// <summary>Determines whether any catalog defines a function permitted by <paramref name="agentConnectedFunctions"/>.</summary>
    public static bool HasAnyAgentCallableFunction(
        AgentCallableFunctions? agentConnectedFunctions,
        IReadOnlyList<A2uiCatalog> catalogs)
    {
        if (agentConnectedFunctions is null)
        {
            return false;
        }

        agentConnectedFunctions.ValidateAgainstCatalogs(catalogs);

        foreach (var cat in catalogs)
        {
            var defined = AgentCallableFunctions.GetDefinedFunctionNames(cat.CatalogSchema);
            if (defined.Count == 0)
            {
                continue;
            }

            var allowed = agentConnectedFunctions.AllowedNamesForCatalog(cat.CatalogId);
            if (allowed is null || defined.Overlaps(allowed))
            {
                return true;
            }
        }

        return false;
    }

    private static HashSet<string> CollectRefs(JsonNode? node)
    {
        var refs = new HashSet<string>(StringComparer.Ordinal);
        CollectRefsRecursive(node, refs);
        return refs;
    }

    private static void CollectRefsRecursive(JsonNode? node, HashSet<string> refs)
    {
        if (node is JsonObject obj)
        {
            foreach (var (key, value) in obj)
            {
                if (key == "$ref" && value is JsonValue rv && rv.TryGetValue<string>(out var refStr))
                {
                    refs.Add(refStr);
                }
                else
                {
                    CollectRefsRecursive(value, refs);
                }
            }
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
            {
                CollectRefsRecursive(item, refs);
            }
        }
    }

    private static JsonObject ReachableDefs(
        JsonObject defs,
        IEnumerable<string> roots,
        string refPrefix)
    {
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(roots);
        while (queue.Count > 0)
        {
            var name = queue.Dequeue();
            if (defs.ContainsKey(name) && reachable.Add(name))
            {
                foreach (var r in CollectRefs(defs[name]))
                {
                    if (r.StartsWith(refPrefix, StringComparison.Ordinal))
                    {
                        queue.Enqueue(r[refPrefix.Length..]);
                    }
                }
            }
        }

        var result = new JsonObject();
        foreach (var (name, value) in defs)
        {
            if (reachable.Contains(name))
            {
                result[name] = value?.DeepClone();
            }
        }

        return result;
    }

    private static bool ReferencesCallRendererFunction(JsonObject entry)
    {
        if (entry["$ref"]?.GetValue<string>() is { } refVal &&
            refVal.EndsWith($"/{CallRendererFunctionDef}", StringComparison.Ordinal))
        {
            return true;
        }

        if (entry["required"] is JsonArray reqArr &&
            reqArr.Any(r => r?.GetValue<string>() == CallRendererFunctionProperty))
        {
            return true;
        }

        return false;
    }
}
