using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;

/// <summary>
/// Shared catalog list invariants and lookup helpers used across inference formats.
/// </summary>
public static class CatalogHelpers
{
    /// <summary>
    /// Synthetic catalog identifier sentinel representing mixed-catalog mode.
    /// </summary>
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
    /// <param name="catalogs">The catalogs to validate.</param>
    /// <returns>An immutable list of validated <see cref="A2uiCatalog"/> instances.</returns>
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
    /// Validates that mixed-catalog mode is only used on protocol version 1.0 or later.
    /// </summary>
    /// <param name="catalogs">The catalogs to validate.</param>
    /// <returns>An immutable list of validated <see cref="A2uiCatalog"/> instances.</returns>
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

    /// <summary>
    /// Returns the single surface-level catalog ID when exactly one non-empty catalog is present; otherwise <c>null</c>.
    /// </summary>
    /// <param name="catalogs">The active catalogs.</param>
    /// <returns>The single catalog ID, or <c>null</c> in multi-catalog mode or when empty.</returns>
    public static string? SurfaceCatalogId(IReadOnlyList<A2uiCatalog> catalogs)
    {
        if (catalogs.Count != 1)
            return null;
        var catId = catalogs[0].CatalogId;
        return !string.IsNullOrEmpty(catId) ? catId : null;
    }

    /// <summary>
    /// Finds all catalog schema helpers that define a component or function with the given name.
    /// </summary>
    /// <param name="helpers">Map of catalog IDs to <see cref="CatalogSchemaHelper"/> instances.</param>
    /// <param name="kind">The definition kind (<c>"component"</c> or function).</param>
    /// <param name="name">The component or function name to look up.</param>
    /// <returns>A list of helpers whose catalogs define <paramref name="name"/>.</returns>
    public static List<CatalogSchemaHelper> CatalogsDefining(
        IReadOnlyDictionary<string, CatalogSchemaHelper> helpers,
        string kind,
        string name)
    {
        return helpers.Values
            .Where(h => kind == "component" ? h.Components.ContainsKey(name) : h.Functions.ContainsKey(name))
            .ToList();
    }

    /// <summary>
    /// Returns the wire-format protocol version string shared by <paramref name="catalogs"/>.
    /// </summary>
    /// <param name="catalogs">A non-empty list of validated catalogs.</param>
    /// <returns>The wire-format protocol version string (for example, <c>"v1.0"</c>).</returns>
    public static string CatalogsProtocolVersion(IReadOnlyList<A2uiCatalog> catalogs) =>
        catalogs[0].Version.WireValue();

    /// <summary>
    /// Validates <paramref name="catalogs"/> for mixed-catalog compatibility and builds per-catalog <see cref="CatalogSchemaHelper"/> instances.
    /// </summary>
    /// <param name="catalogs">The catalogs to index.</param>
    /// <param name="version">Optional protocol version override; defaults to the catalog protocol version.</param>
    /// <returns>A tuple containing the validated catalogs, resolved wire version, and helper dictionary keyed by catalog ID.</returns>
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

    /// <summary>
    /// Collects distinct function names across v1.0+ catalogs that can be invoked directly by an agent without user activation.
    /// </summary>
    /// <param name="catalogs">The catalogs to inspect.</param>
    /// <returns>An ordered list of unique agent-callable function names.</returns>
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

    /// <summary>
    /// Normalizes prompt example messages by filling in missing protocol versions, surface IDs, catalog IDs, and v1.0 function call envelopes.
    /// </summary>
    /// <param name="messages">The raw example messages to normalize.</param>
    /// <param name="version">The target protocol version string.</param>
    /// <param name="defaultCatalogId">The default catalog ID to insert when omitted, or <c>null</c>.</param>
    /// <param name="defaultSurfaceId">The default surface ID to insert when omitted.</param>
    /// <returns>A normalized list of canonical A2UI message objects.</returns>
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
