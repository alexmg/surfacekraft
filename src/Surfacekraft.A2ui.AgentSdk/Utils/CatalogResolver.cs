using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Resolves active <see cref="A2uiCatalog"/> instances from registered configs and renderer capabilities.
/// </summary>
public static partial class CatalogResolver
{
    internal const string V08Key = "v0.8";
    internal const string V09Key = "v0.9";
    internal const string V091Key = "v0.9.1";
    internal const string V10Key = "1.0";

    internal static readonly IReadOnlyList<string> V08Keys = [V08Key];
    internal static readonly IReadOnlyList<string> V09Keys = [V091Key, V09Key];
    internal static readonly IReadOnlyList<string> V10Keys = [V10Key];

    private static readonly HashSet<string> EntryFields = new(StringComparer.Ordinal)
    {
        A2uiConstants.SupportedCatalogIdsKey,
        A2uiConstants.InlineCatalogsKey,
    };

    private static readonly HashSet<string> LiteralValueKeywords = new(StringComparer.Ordinal)
    {
        "const",
        "default",
        "enum",
        "examples",
    };

    private static readonly string[] SchemaCompositeKeywords =
    [
        "allOf",
        "anyOf",
        "oneOf",
        "not",
    ];

    private static readonly HashSet<string> SchemaMapKeywords = new(StringComparer.Ordinal)
    {
        "$defs",
        "components",
        "definitions",
        "dependencies",
        "dependentSchemas",
        "functions",
        "patternProperties",
        "properties",
        "styles",
    };

    private static readonly ConcurrentDictionary<A2uiVersion, HashSet<string>> CommonTypeDefsCache = new();

    [GeneratedRegex(@"^(?:0|[1-9][0-9]*)\z", RegexOptions.Compiled)]
    private static partial Regex ArrayIndexRegex();

    [GeneratedRegex(@"~(?![01])", RegexOptions.Compiled)]
    private static partial Regex InvalidEscapeRegex();

    /// <summary>
    /// Selects and validates the ordered list of catalogs matching <paramref name="rendererCapabilities"/>.
    /// </summary>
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
        var keys = GetCapabilitiesKeys(protocolVersion);
        foreach (var catalog in registered.Skip(1))
        {
            var otherVersion = A2uiVersionExtensions.ToProtocolVersion(catalog.ProtocolVersion);
            var otherKeys = GetCapabilitiesKeys(otherVersion);
            if (!otherKeys.SequenceEqual(keys, StringComparer.Ordinal))
            {
                throw new A2uiCatalogError(
                    $"The registered catalogs read different capabilities entries: '{registered[0].CatalogId}' reads {QuoteKeys(keys)} and '{catalog.CatalogId}' reads {QuoteKeys(otherKeys)}.");
            }
        }

        var entries = GetCapabilitiesEntries(rendererCapabilities, keys);
        var candidates = new List<(JsonObject Entry, List<A2uiCatalog> InlineCatalogs)>(entries.Count);
        foreach (var (entryKey, entry) in entries)
        {
            var entryVersion = A2uiVersionExtensions.ToProtocolVersion(entryKey);
            var inlineCatalogs = new List<A2uiCatalog>();
            if (entry[A2uiConstants.InlineCatalogsKey] is JsonArray inlineArr)
            {
                foreach (var item in inlineArr)
                {
                    if (item is not JsonObject doc)
                    {
                        throw new A2uiCatalogError($"Invalid inline catalog in '{entryKey}' renderer capabilities.");
                    }

                    var parsed = A2uiCatalog.FromJson(doc, protocolVersion: entryVersion.CanonicalValue());
                    ValidateInlineCatalogLocalRefs(
                        doc,
                        parsed.CatalogId,
                        A2uiVersionExtensions.ToProtocolVersion(parsed.ProtocolVersion));
                    inlineCatalogs.Add(parsed);
                }
            }

            candidates.Add((entry, inlineCatalogs));
        }

        var registeredById = new Dictionary<string, A2uiCatalog>(StringComparer.Ordinal);
        foreach (var catalog in registered)
        {
            registeredById.TryAdd(catalog.CatalogId, catalog);
        }

        foreach (var (entry, inlineCatalogs) in candidates)
        {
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

            if (activeOrder.Count > 0)
            {
                return activeOrder.Select(id => active[id]).ToList();
            }
        }

        throw new A2uiCatalogError(
            $"No client-supported catalog found on the agent side. Agent-supported catalogs are: [{string.Join(", ", registeredById.Keys)}]");
    }

    internal static IReadOnlyList<string> GetCapabilitiesKeys(A2uiVersion version) => version switch
    {
        A2uiVersion.V08 => V08Keys,
        A2uiVersion.V09 => V09Keys,
        A2uiVersion.V091 => V09Keys,
        A2uiVersion.V10 => V10Keys,
        _ => throw new A2uiCatalogError($"Unsupported protocol version '{version}'."),
    };

    internal static bool IsBareEntry(JsonObject capabilities) =>
        EntryFields.Any(capabilities.ContainsKey);

    internal static string QuoteKeys(IReadOnlyList<string> keys) =>
        string.Join(" or ", keys.Select(k => $"'{k}'"));

    internal static void ValidateInlineCatalogLocalRefs(
        JsonObject document,
        string catalogId,
        A2uiVersion protocolVersion)
    {
        var commonDefs = CommonTypeDefsCache.GetOrAdd(protocolVersion, static ver =>
        {
            var schema = SchemaPruning.LoadCommonTypesSchema(ver.CanonicalValue());
            var defs = schema?["$defs"] as JsonObject ?? schema?["definitions"] as JsonObject;
            return defs is not null
                ? defs.Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);
        });

        var stack = new Stack<(JsonNode? Node, bool InSchemaMap)>();
        stack.Push((document, false));

        while (stack.Count > 0)
        {
            var (node, inSchemaMap) = stack.Pop();
            if (node is JsonArray arr)
            {
                for (var i = arr.Count - 1; i >= 0; i--)
                {
                    stack.Push((arr[i], false));
                }

                continue;
            }

            if (node is not JsonObject obj)
            {
                continue;
            }

            if (!inSchemaMap &&
                obj.TryGetPropertyValue("$ref", out var refNode) &&
                refNode is JsonValue rv &&
                rv.TryGetValue<string>(out var refStr) &&
                refStr.StartsWith('#') &&
                !IsResolvableLocalRef(document, refStr, commonDefs))
            {
                throw new A2uiCatalogError(
                    $"Inline catalog '{catalogId}' contains an unresolvable local $ref '{refStr}'.");
            }

            EnqueueObjectChildren(obj, document, inSchemaMap, stack);
        }
    }

    private static bool IsResolvableLocalRef(
        JsonObject document,
        string refStr,
        HashSet<string> commonDefs)
    {
        if (refStr == "#")
        {
            return true;
        }

        if (!refStr.StartsWith("#/", StringComparison.Ordinal))
        {
            return false;
        }

        var rawTokens = refStr[2..].Split('/');
        if (rawTokens.Any(t => InvalidEscapeRegex().IsMatch(t)))
        {
            return false;
        }

        var segments = rawTokens
            .Select(t => t.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal))
            .ToArray();
        if (FollowPointer(document, segments) is JsonObject)
        {
            return true;
        }

        return segments.Length == 2 && segments[0] == "$defs" && commonDefs.Contains(segments[1]);
    }

    private static JsonNode? FollowPointer(JsonObject document, string[] segments)
    {
        JsonNode? curr = document;
        foreach (var segment in segments)
        {
            if (curr is JsonObject map && map.TryGetPropertyValue(segment, out var next))
            {
                curr = next;
            }
            else if (curr is JsonArray list &&
                     ArrayIndexRegex().IsMatch(segment) &&
                     int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var idx) &&
                     idx < list.Count)
            {
                curr = list[idx];
            }
            else
            {
                return null;
            }
        }

        return curr;
    }

    private static bool IsFlatThemeMap(JsonObject value)
    {
        if (value["$ref"] is JsonValue rv && rv.TryGetValue<string>(out _))
        {
            return false;
        }

        if (value["type"] is JsonArray ||
            (value["type"] is JsonValue tv && tv.TryGetValue<string>(out _)))
        {
            return false;
        }

        if (value["properties"] is JsonObject)
        {
            return false;
        }

        return !SchemaCompositeKeywords.Any(value.ContainsKey);
    }

    private static bool IsSchemaMapChild(
        JsonObject parent,
        JsonObject document,
        string key,
        JsonNode? value)
    {
        if (value is not JsonObject valueObj)
        {
            return false;
        }

        if (SchemaMapKeywords.Contains(key))
        {
            return true;
        }

        return ReferenceEquals(parent, document) && key == "theme" && IsFlatThemeMap(valueObj);
    }

    private static void EnqueueObjectChildren(
        JsonObject node,
        JsonObject document,
        bool inSchemaMap,
        Stack<(JsonNode? Node, bool InSchemaMap)> stack)
    {
        var items = node.ToList();
        if (inSchemaMap)
        {
            for (var i = items.Count - 1; i >= 0; i--)
            {
                stack.Push((items[i].Value, false));
            }

            return;
        }

        for (var i = items.Count - 1; i >= 0; i--)
        {
            var (key, value) = items[i];
            if (!LiteralValueKeywords.Contains(key))
            {
                stack.Push((value, IsSchemaMapChild(node, document, key, value)));
            }
        }
    }

    private static List<(string Key, JsonObject Entry)> GetCapabilitiesEntries(
        JsonNode rendererCapabilities,
        IReadOnlyList<string> keys)
    {
        if (rendererCapabilities is not JsonObject capabilities)
        {
            throw new A2uiValidationError(
                $"Renderer capabilities must be a mapping, got {rendererCapabilities.GetType().Name}.");
        }

        var present = new List<(string Key, JsonNode? Node)>();
        foreach (var key in keys)
        {
            if (capabilities.ContainsKey(key))
            {
                present.Add((key, capabilities[key]));
            }
        }

        if (present.Count == 0 && ReferenceEquals(keys, V08Keys) && IsBareEntry(capabilities))
        {
            present.Add((keys[0], capabilities));
        }

        if (present.Count == 0)
        {
            throw new A2uiValidationError(
                $"The renderer capabilities have no {QuoteKeys(keys)} entry, which the registered catalogs read.");
        }

        var validated = new List<(string Key, JsonObject Entry)>(present.Count);
        foreach (var (key, entryNode) in present)
        {
            if (entryNode is not JsonObject entry)
            {
                throw new A2uiValidationError($"Invalid '{key}' renderer capabilities: entry must be an object.");
            }

            ValidateCapabilitiesEntry(entry, key, throwCatalogErrorOnAllErrors: false);
            validated.Add((key, entry));
        }

        return validated;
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
