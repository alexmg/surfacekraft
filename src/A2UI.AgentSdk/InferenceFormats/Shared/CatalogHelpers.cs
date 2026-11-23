using System.Text.Json.Nodes;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Exceptions;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.InferenceFormats.Shared;

/// <summary>
/// Shared catalog list invariants and lookup helpers used across inference formats.
/// </summary>
public static class CatalogHelpers
{
    public const string MixedCatalogsId = "mixed_catalogs";

    private static readonly string[] VersionedOperationKeys =
    [
        "createSurface",
        "updateComponents",
        "updateDataModel",
        "deleteSurface",
        "callFunction",
        "callRendererFunction"
    ];

    private static readonly string[] V08OperationKeys =
    [
        "beginRendering",
        "surfaceUpdate",
        "dataModelUpdate"
    ];

    private static readonly string[] SurfaceOperationKeys =
    [
        "createSurface",
        "updateComponents",
        "updateDataModel",
        "deleteSurface"
    ];

    /// <summary>
    /// Validates a non-empty catalog list and returns an immutable copy.
    /// Checks protocol version uniformity and unique catalog IDs when multiple catalogs are provided.
    /// </summary>
    public static IReadOnlyList<A2uiCatalog> CheckCatalogs(IEnumerable<A2uiCatalog> catalogs)
    {
        var items = catalogs?.ToList() ?? [];
        if (items.Count == 0)
            throw new A2uiCatalogError("catalogs must not be empty.");

        var versions = new List<A2uiVersion>();
        var seenVersions = new HashSet<A2uiVersion>();
        foreach (var cat in items)
        {
            if (seenVersions.Add(cat.Version))
                versions.Add(cat.Version);
        }

        if (versions.Count > 1)
        {
            var joined = string.Join(", ", versions.Select(v => v.WireValue()));
            throw new A2uiCatalogError(
                $"All catalogs in a single request must share a protocol version; got: {joined}.");
        }

        if (items.Count > 1)
        {
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var cat in items)
            {
                if (string.IsNullOrEmpty(cat.CatalogId))
                    throw new A2uiCatalogError("Every catalog must have a non-empty catalog_id.");
                if (!seenIds.Add(cat.CatalogId))
                    throw new A2uiCatalogError($"Duplicate catalog_id '{cat.CatalogId}' in catalogs.");
            }
        }

        return items;
    }

    /// <summary>
    /// Validates that mixed-catalog mode is only used on protocol version 1.0+.
    /// </summary>
    public static IReadOnlyList<A2uiCatalog> CheckMixedCatalogs(IEnumerable<A2uiCatalog> catalogs)
    {
        var checkedCatalogs = CheckCatalogs(catalogs);
        if (checkedCatalogs.Count > 1 && !checkedCatalogs[0].Version.IsAtLeastVersion(A2uiVersion.V10))
        {
            throw new A2uiCatalogError(
                $"Multiple catalogs (mixed_catalogs) require protocol version >= 1.0; got {checkedCatalogs[0].Version.WireValue()}.");
        }
        return checkedCatalogs;
    }

    public static string? SurfaceCatalogId(IReadOnlyList<A2uiCatalog> catalogs)
    {
        if (catalogs.Count != 1)
            return null;
        var catId = catalogs[0].CatalogId;
        return !string.IsNullOrEmpty(catId) ? catId : null;
    }

    public static List<CatalogSchemaHelper> CatalogsDefining(
        IReadOnlyDictionary<string, CatalogSchemaHelper> helpers,
        string kind,
        string name)
    {
        return helpers.Values
            .Where(h => kind == "component" ? h.Components.ContainsKey(name) : h.Functions.ContainsKey(name))
            .ToList();
    }

    public static string CatalogsProtocolVersion(IReadOnlyList<A2uiCatalog> catalogs) =>
        catalogs[0].Version.WireValue();

    public static (IReadOnlyList<A2uiCatalog> Catalogs, string Version, Dictionary<string, CatalogSchemaHelper> Helpers)
        BuildCatalogHelpers(IEnumerable<A2uiCatalog> catalogs, string? version = null)
    {
        var checkedCatalogs = CheckMixedCatalogs(catalogs);
        var resolvedVersion = version ?? CatalogsProtocolVersion(checkedCatalogs);
        var helpers = new Dictionary<string, CatalogSchemaHelper>(StringComparer.Ordinal);
        foreach (var cat in checkedCatalogs)
        {
            var key = cat.CatalogId ?? "";
            helpers[key] = new CatalogSchemaHelper(cat, resolvedVersion);
        }
        return (checkedCatalogs, resolvedVersion, helpers);
    }

    public static List<string> GetAgentCallableFunctions(IReadOnlyList<A2uiCatalog> catalogs)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var names = new List<string>();
        foreach (var catalog in catalogs)
        {
            if (!catalog.Version.IsAtLeastVersion(A2uiVersion.V10))
                continue;

            foreach (var fn in catalog.Functions.Values)
            {
                if (!fn.RequiresUserActivation &&
                    fn.AllowedCallers is "agentOnly" or "rendererOrAgent" &&
                    seen.Add(fn.Name))
                {
                    names.Add(fn.Name);
                }
            }
        }
        return names;
    }

    public static List<JsonObject> NormalizePromptExampleMessages(
        IEnumerable<JsonObject> messages,
        string version,
        string? defaultCatalogId,
        string defaultSurfaceId = "main")
    {
        var normalized = new List<JsonObject>();
        foreach (var item in messages)
        {
            var d = (JsonObject)item.DeepClone();
            if (d.ContainsKey("version"))
            {
                var vNode = d["version"];
                var vStr = vNode?.ToString();
                if (vNode is null || string.IsNullOrEmpty(vStr))
                    throw new A2uiValidationError("Version cannot be None or empty.");
                if (vStr.StartsWith("0.", StringComparison.Ordinal))
                    d["version"] = $"v{vStr}";
            }

            if (!d.ContainsKey("version") &&
                !V08OperationKeys.Any(d.ContainsKey) &&
                VersionedOperationKeys.Any(d.ContainsKey))
            {
                d["version"] = version;
            }

            foreach (var k in SurfaceOperationKeys)
            {
                if (d[k] is JsonObject sub)
                {
                    if (!sub.ContainsKey("surfaceId") || sub["surfaceId"] is null)
                        sub["surfaceId"] = defaultSurfaceId;
                    if (k == "createSurface" &&
                        (!sub.ContainsKey("catalogId") || string.IsNullOrEmpty(sub["catalogId"]?.GetValue<string>())) &&
                        defaultCatalogId is not null)
                    {
                        sub["catalogId"] = defaultCatalogId;
                    }
                }
            }

            if (d["callFunction"] is JsonObject cf && !d.ContainsKey("callRendererFunction"))
            {
                d.Remove("callFunction");
                var cfNorm = (JsonObject)cf.DeepClone();
                if (defaultCatalogId is not null && !cfNorm.ContainsKey("catalogId"))
                    cfNorm["catalogId"] = defaultCatalogId;

                var fnCallId = "call_1";
                if (d.TryGetPropertyValue("functionCallId", out var idNode))
                {
                    d.Remove("functionCallId");
                    if (idNode is not null)
                        fnCallId = idNode.ToString();
                }

                d["callRendererFunction"] = new JsonObject
                {
                    ["functionCallId"] = fnCallId,
                    ["callFunction"] = cfNorm
                };
            }

            normalized.Add(d);
        }

        return MessageHelpers.ToMessageModels(normalized);
    }
}
