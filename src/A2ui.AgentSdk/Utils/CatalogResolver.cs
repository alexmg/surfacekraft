using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.Utils;

public static class CatalogResolver
{
    internal const string V08Key = "v0.8";
    internal const string V09Key = "v0.9";
    internal const string V10Key = "1.0";

    private static readonly HashSet<string> EntryFields = new(StringComparer.Ordinal)
    {
        A2uiConstants.SupportedCatalogIdsKey,
        A2uiConstants.InlineCatalogsKey,
    };

    public static IReadOnlyList<A2uiCatalog> ResolveCatalogs(
        IReadOnlyList<CatalogConfig> catalogs,
        JsonNode? rendererCapabilities,
        bool acceptsInlineCatalogs = false)
    {
        ArgumentNullException.ThrowIfNull(catalogs);

        var registered = catalogs.Select(c => c.TransformedCatalog).ToList();
        if (rendererCapabilities is null)
        {
            return registered;
        }

        if (registered.Count == 0)
        {
            throw new A2uiCatalogError(
                "No catalogs are registered, so none of the renderer's catalogs can be resolved.");
        }

        var protocolVersion = A2uiVersionExtensions.ToProtocolVersion(registered[0].ProtocolVersion);
        var key = GetCapabilitiesKey(protocolVersion);
        foreach (var catalog in registered.Skip(1))
        {
            var otherVersion = A2uiVersionExtensions.ToProtocolVersion(catalog.ProtocolVersion);
            var otherKey = GetCapabilitiesKey(otherVersion);
            if (otherKey != key)
            {
                throw new A2uiCatalogError(
                    $"The registered catalogs read different capabilities entries: '{registered[0].CatalogId}' reads '{key}' and '{catalog.CatalogId}' reads '{otherKey}'.");
            }
        }

        var entry = GetCapabilitiesEntry(rendererCapabilities, key);
        var inlineCatalogs = new List<A2uiCatalog>();
        if (entry[A2uiConstants.InlineCatalogsKey] is JsonArray inlineArr)
        {
            foreach (var item in inlineArr)
            {
                if (item is not JsonObject doc)
                {
                    throw new A2uiCatalogError($"Invalid inline catalog in '{key}' renderer capabilities.");
                }

                inlineCatalogs.Add(A2uiCatalog.FromJson(doc, protocolVersion: protocolVersion.CanonicalValue()));
            }
        }

        var registeredById = new Dictionary<string, A2uiCatalog>(StringComparer.Ordinal);
        foreach (var catalog in registered)
        {
            registeredById.TryAdd(catalog.CatalogId, catalog);
        }

        var activeOrder = new List<string>();
        var active = new Dictionary<string, A2uiCatalog>(StringComparer.Ordinal);
        if (entry[A2uiConstants.SupportedCatalogIdsKey] is JsonArray supportedArr)
        {
            foreach (var idNode in supportedArr)
            {
                if (idNode is JsonValue val &&
                    val.TryGetValue<string>(out var catalogId) &&
                    registeredById.TryGetValue(catalogId, out var matched) &&
                    active.TryAdd(catalogId, matched))
                {
                    activeOrder.Add(catalogId);
                }
            }
        }

        if (acceptsInlineCatalogs)
        {
            foreach (var inlineCatalog in inlineCatalogs)
            {
                if (active.TryAdd(inlineCatalog.CatalogId, inlineCatalog))
                {
                    activeOrder.Add(inlineCatalog.CatalogId);
                }
            }
        }

        if (activeOrder.Count == 0)
        {
            throw new A2uiCatalogError(
                $"No client-supported catalog found on the agent side. Agent-supported catalogs are: [{string.Join(", ", registeredById.Keys)}]");
        }

        return activeOrder.Select(id => active[id]).ToList();
    }

    internal static string GetCapabilitiesKey(A2uiVersion version) => version switch
    {
        A2uiVersion.V08 => V08Key,
        A2uiVersion.V09 => V09Key,
        A2uiVersion.V091 => V09Key,
        A2uiVersion.V10 => V10Key,
        _ => throw new A2uiCatalogError($"Unsupported protocol version '{version}'."),
    };

    internal static bool IsBareEntry(JsonObject capabilities) =>
        EntryFields.Any(capabilities.ContainsKey);

    private static JsonObject GetCapabilitiesEntry(JsonNode rendererCapabilities, string key)
    {
        if (rendererCapabilities is not JsonObject capabilities)
        {
            throw new A2uiValidationError(
                $"Renderer capabilities must be a mapping, got {rendererCapabilities.GetType().Name}.");
        }

        capabilities.TryGetPropertyValue(key, out var entryNode);
        if (entryNode is null && key == V08Key && IsBareEntry(capabilities))
        {
            entryNode = capabilities;
        }

        if (entryNode is null)
        {
            throw new A2uiValidationError(
                $"The renderer capabilities have no '{key}' entry, which the registered catalogs read.");
        }

        if (entryNode is not JsonObject entry)
        {
            throw new A2uiValidationError($"Invalid '{key}' renderer capabilities: entry must be an object.");
        }

        ValidateCapabilitiesEntry(entry, key, throwCatalogErrorOnAllErrors: false);
        return entry;
    }

    internal static void ValidateCapabilitiesEntry(
        JsonObject entry,
        string key,
        bool throwCatalogErrorOnAllErrors,
        string? metadataKey = null)
    {
        A2uiError MakeError(string message, bool isInlineError = false)
        {
            if (throwCatalogErrorOnAllErrors || isInlineError)
            {
                return new A2uiCatalogError(message);
            }

            return new A2uiValidationError(message);
        }

        var otherErrors = new List<string>();
        var inlineErrors = new List<string>();

        foreach (var kv in entry)
        {
            if (!EntryFields.Contains(kv.Key))
            {
                otherErrors.Add($"Unknown property '{kv.Key}' in '{key}' renderer capabilities.");
            }
        }

        if (!entry.TryGetPropertyValue(A2uiConstants.SupportedCatalogIdsKey, out var supportedNode) ||
            supportedNode is not JsonArray supportedArr)
        {
            otherErrors.Add($"'{A2uiConstants.SupportedCatalogIdsKey}' must be a list of strings in '{key}' renderer capabilities.");
        }
        else
        {
            foreach (var item in supportedArr)
            {
                if (item is not JsonValue val || !val.TryGetValue<string>(out _))
                {
                    otherErrors.Add($"'{A2uiConstants.SupportedCatalogIdsKey}' items must be strings in '{key}' renderer capabilities.");
                    break;
                }
            }
        }

        if (entry.TryGetPropertyValue(A2uiConstants.InlineCatalogsKey, out var inlineNode) && inlineNode is not null)
        {
            if (inlineNode is not JsonArray inlineArr)
            {
                inlineErrors.Add($"Invalid inline catalog in '{key}' renderer capabilities: 'inlineCatalogs' must be a list.");
            }
            else
            {
                foreach (var item in inlineArr)
                {
                    if (item is not JsonObject)
                    {
                        inlineErrors.Add($"Invalid inline catalog in '{key}' renderer capabilities: each item must be an object.");
                        break;
                    }
                }
            }
        }

        if (otherErrors.Count > 0)
        {
            throw MakeError(otherErrors[0], isInlineError: false);
        }

        if (inlineErrors.Count > 0)
        {
            throw MakeError(inlineErrors[0], isInlineError: true);
        }
    }
}
