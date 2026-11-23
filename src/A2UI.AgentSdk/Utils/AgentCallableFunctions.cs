using System.Text.Json.Nodes;
using A2UI.AgentSdk.Exceptions;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.Utils;

/// <summary>
/// Which catalog functions the agent may call directly via <c>callRendererFunction</c>.
/// Can be constructed around a boolean (<c>true</c> for all functions, <c>false</c> for none),
/// a flat set of function names, or a map of <c>catalogId -&gt; set of function names</c>.
/// </summary>
public sealed class AgentCallableFunctions
{
    public static AgentCallableFunctions None { get; } = new(false);
    public static AgentCallableFunctions All { get; } = new(true);

    public bool IsBool { get; }
    public bool BoolValue { get; }
    public IReadOnlySet<string>? FlatNames { get; }
    public IReadOnlyDictionary<string, IReadOnlySet<string>>? ByCatalog { get; }

    public AgentCallableFunctions(bool allowAll)
    {
        IsBool = true;
        BoolValue = allowAll;
    }

    public AgentCallableFunctions(IEnumerable<string> functionNames)
    {
        FlatNames = new HashSet<string>(functionNames, StringComparer.Ordinal);
    }

    public AgentCallableFunctions(IReadOnlyDictionary<string, IEnumerable<string>> byCatalog)
    {
        var dict = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        foreach (var kvp in byCatalog)
            dict[kvp.Key] = new HashSet<string>(kvp.Value, StringComparer.Ordinal);
        ByCatalog = dict;
    }

    public static implicit operator AgentCallableFunctions(bool allowAll) =>
        allowAll ? All : None;

    /// <summary>
    /// Returns the agent-callable function names for <paramref name="catalogId"/>,
    /// or <c>null</c> if all functions in the catalog are callable.
    /// </summary>
    public IReadOnlySet<string>? AllowedNamesForCatalog(string catalogId)
    {
        if (IsBool)
            return BoolValue ? null : new HashSet<string>(StringComparer.Ordinal);
        if (ByCatalog is not null)
        {
            return ByCatalog.TryGetValue(catalogId, out var set)
                ? set
                : new HashSet<string>(StringComparer.Ordinal);
        }
        return FlatNames ?? new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>
    /// Resolves all allowed function names across <paramref name="catalogs"/> in declaration order.
    /// </summary>
    public List<string> ResolveFunctionNames(IReadOnlyList<A2uiCatalog> catalogs)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var catalog in catalogs)
        {
            var allowed = AllowedNamesForCatalog(catalog.CatalogId);
            foreach (var fnName in GetDefinedFunctionNames(catalog.CatalogSchema))
            {
                if ((allowed is null || allowed.Contains(fnName)) && seen.Add(fnName))
                    result.Add(fnName);
            }
        }
        return result;
    }

    /// <summary>
    /// Validates <c>agentConnectedFunctions</c> against <paramref name="catalogs"/>.
    /// </summary>
    public void ValidateAgainstCatalogs(IReadOnlyList<A2uiCatalog> catalogs)
    {
        if (IsBool) return;

        var byId = new Dictionary<string, A2uiCatalog>(StringComparer.Ordinal);
        foreach (var c in catalogs)
        {
            if (!string.IsNullOrEmpty(c.CatalogId))
                byId[c.CatalogId] = c;
        }

        if (ByCatalog is not null)
        {
            foreach (var (catId, names) in ByCatalog)
            {
                if (!byId.TryGetValue(catId, out var cat))
                {
                    var known = string.Join(", ", byId.Keys.OrderBy(k => k, StringComparer.Ordinal));
                    throw new A2uiCatalogError(
                        $"agent_connected_functions references unknown catalog '{catId}'. Loaded catalogs: {(string.IsNullOrEmpty(known) ? "none" : known)}.");
                }
                CheckNamesInCatalog(names, [cat], $" in catalog '{catId}'");
            }
            return;
        }

        if (FlatNames is not null)
            CheckNamesInCatalog(FlatNames, catalogs, "");
    }

    private static void CheckNamesInCatalog(
        IReadOnlySet<string> names,
        IReadOnlyList<A2uiCatalog> catalogs,
        string scope)
    {
        var defined = new HashSet<string>(StringComparer.Ordinal);
        foreach (var cat in catalogs)
        {
            foreach (var fnName in GetDefinedFunctionNames(cat.CatalogSchema))
                defined.Add(fnName);
        }

        var unknown = names.Where(n => !defined.Contains(n)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (unknown.Count > 0)
        {
            var available = string.Join(", ", defined.OrderBy(k => k, StringComparer.Ordinal));
            var unknownQuoted = string.Join(", ", unknown.Select(u => $"'{u}'"));
            throw new A2uiCatalogError(
                $"Unknown function(s) in agent_connected_functions{scope}: {unknownQuoted}. Available functions: {(string.IsNullOrEmpty(available) ? "none" : available)}.");
        }
    }

    public static HashSet<string> GetDefinedFunctionNames(JsonObject schema)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (schema["functions"] is JsonObject fnMap)
        {
            foreach (var kvp in fnMap)
                names.Add(kvp.Key);
        }
        else if (schema["functions"] is JsonArray fnList)
        {
            foreach (var item in fnList)
            {
                if (item is JsonObject fnObj && fnObj["name"]?.GetValue<string>() is { } n)
                    names.Add(n);
            }
        }
        if (schema["$defs"] is JsonObject defs &&
            defs["anyFunction"] is JsonObject anyFn &&
            anyFn["oneOf"] is JsonArray oneOf)
        {
            foreach (var refItem in oneOf)
            {
                if (refItem is JsonObject refObj && refObj["$ref"]?.GetValue<string>() is { } refStr &&
                    refStr.StartsWith("#/functions/", StringComparison.Ordinal))
                {
                    names.Add(refStr["#/functions/".Length..]);
                }
            }
        }
        return names;
    }
}
