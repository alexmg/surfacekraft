using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.CatalogTransformers;
using A2UI.AgentSdk.InferenceFormats;
using A2UI.AgentSdk.InferenceFormats.DirectJson;
using A2UI.AgentSdk.InferenceFormats.Express;
using A2UI.AgentSdk.Processor;
using A2UI.AgentSdk.Schema;
using A2UI.AgentSdk.Transformers.Macros;

namespace A2uiPlayground.Sample;

/// <summary>
/// Loads CopilotKit Playground's exported A2UI 1.0 catalog from the submodule, expands
/// server-side macros (<c>FlightCard</c>, <c>ProductCard</c>) via <see cref="MacroExpander"/>,
/// prunes unimplemented external-API macros (<c>WeatherReport</c>), and exposes
/// <see cref="A2uiGenerator"/>, <see cref="ExpressDecompiler"/>, pending-child inspection,
/// and identifier normalization for <c>POST /api/express</c>.
/// </summary>
public sealed partial class CatalogService
{
    /// <summary>Macros that require external data loaders not wired into this sample and are pruned from inference.</summary>
    public static readonly IReadOnlySet<string> PrunedServerMacros = new HashSet<string>(StringComparer.Ordinal)
    {
        "WeatherReport",
    };

    /// <summary>All server-only macro components absent from the client transport catalog.</summary>
    public static readonly IReadOnlySet<string> ServerOnlyMacros = new HashSet<string>(StringComparer.Ordinal)
    {
        "FlightCard",
        "ProductCard",
        "WeatherReport",
    };

    private static readonly string[] RelativeCatalogSegments =
    [
        "CopilotKit",
        "examples",
        "showcases",
        "a2ui-playground",
        "src",
        "a2ui",
        "export",
        "inference-catalog.json",
    ];

    private readonly A2uiGenerator _generator;
    private readonly ExpressDecompiler _decompiler;
    private readonly MacroExpander _macroExpander;
    private readonly JsonObject _rendererCapabilities;

    public CatalogService(
        PlaygroundOptions options,
        IHostEnvironment environment,
        ILoggerFactory loggerFactory)
    {
        var catalogPath = ResolveCatalogPath(options.CatalogPath, environment.ContentRootPath);
        CatalogPath = catalogPath;

        var rawCatalog = new FileSystemCatalogProvider(catalogPath).Load();

        var inferenceComponents = rawCatalog.Components.Keys
            .Where(name => !PrunedServerMacros.Contains(name))
            .ToList();
        var transportComponents = rawCatalog.Components.Keys
            .Where(name => !ServerOnlyMacros.Contains(name))
            .ToList();

        var inferenceConfig = new CatalogConfig(
            rawCatalog,
            transformers: [new ComponentPruningTransformer(inferenceComponents)],
            loggerFactory: loggerFactory);
        var transportCatalog = new ComponentPruningTransformer(transportComponents).Transform(rawCatalog);

        Catalog = inferenceConfig.TransformedCatalog;
        TransportCatalog = transportCatalog;
        CatalogId = Catalog.CatalogId;

        _macroExpander = new MacroExpander(
            macros: PlaygroundMacros.All,
            catalogId: CatalogId,
            baseCatalogs: [transportCatalog],
            protocolVersion: "1.0",
            onError: MacroErrorPolicy.Passthrough,
            loggerFactory: loggerFactory);

        _generator = new A2uiGenerator([inferenceConfig], loggerFactory: loggerFactory);
        _decompiler = new ExpressDecompiler([Catalog], "1.0", loggerFactory: loggerFactory);
        _rendererCapabilities = new JsonObject
        {
            ["1.0"] = new JsonObject
            {
                ["supportedCatalogIds"] = new JsonArray(CatalogId),
            },
        };
    }

    public string CatalogPath { get; }
    public string CatalogId { get; }
    public A2uiCatalog Catalog { get; }
    public A2uiCatalog TransportCatalog { get; }

    public A2uiRequestProcessor CreateProcessor(string surfaceId, string format)
    {
        InferenceFormatFactory factory = string.Equals(format, "json", StringComparison.OrdinalIgnoreCase)
            ? new DirectJsonFormatFactory()
            : new ExpressFormatFactory(surfaceId: surfaceId);

        return _generator.CreateProcessor(_rendererCapabilities, factory);
    }

    /// <summary>
    /// Expands server-side macro components (<c>FlightCard</c>, <c>ProductCard</c>) inside
    /// compiled A2UI operations into standard Playground primitives before transport delivery.
    /// </summary>
    public IReadOnlyList<JsonObject> ExpandMacros(IReadOnlyList<JsonObject> operations, string surfaceId)
    {
        if (operations.Count == 0)
        {
            return operations;
        }

        var surfaceCatalogs = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [surfaceId] = CatalogId,
        };

        foreach (var op in operations)
        {
            foreach (var key in new[] { "createSurface", "updateComponents" })
            {
                if (op[key] is JsonObject body &&
                    body["surfaceId"] is JsonValue sidVal &&
                    sidVal.TryGetValue<string>(out var opSurfaceId) &&
                    !string.IsNullOrEmpty(opSurfaceId))
                {
                    surfaceCatalogs[opSurfaceId] = CatalogId;
                }
            }
        }

        return _macroExpander.TransformToTransport(operations, surfaceCatalogs: surfaceCatalogs);
    }

    public string DecompileRaw(IEnumerable<JsonObject> operations) =>
        _decompiler.Decompile(operations, includeTags: false);

    public (string Express, int Renamed) DecompileToExpress(IReadOnlyList<JsonObject> operations)
    {
        var (normalizedOps, renamed) = WithIdentifierIds(operations);
        var express = _decompiler.Decompile(normalizedOps, includeTags: false);
        return (express, renamed);
    }

    /// <summary>
    /// Returns component IDs referenced as children by <paramref name="components"/> that have
    /// not been written yet, in discovery order (used for progressive <c>Blueprint</c> frames).
    /// </summary>
    public IReadOnlyList<string> GetPendingChildren(IReadOnlyList<JsonObject> components)
    {
        var written = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comp in components)
        {
            var id = comp["id"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(id))
            {
                written.Add(id);
            }
        }

        var pending = new List<string>();
        var seenPending = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comp in components)
        {
            var type = comp["component"]?.GetValue<string>();
            if (string.IsNullOrEmpty(type) || !Catalog.ComponentRefMap.TryGetValue(type, out var spec))
            {
                continue;
            }

            foreach (var (refId, _) in spec.ExtractChildReferences(comp))
            {
                if (!written.Contains(refId) && seenPending.Add(refId))
                {
                    pending.Add(refId);
                }
            }
        }

        return pending;
    }

    /// <summary>
    /// Renames non-identifier component IDs (e.g. <c>f-nonstop</c>) and all schema-declared child
    /// references to valid Express identifiers (<c>f_nonstop</c>), matching the Playground's
    /// <c>POST /api/express</c> contract.
    /// </summary>
    public (List<JsonObject> Ops, int Renamed) WithIdentifierIds(IReadOnlyList<JsonObject> operations)
    {
        var allIds = new List<string>();
        foreach (var op in operations)
        {
            CollectComponentIds(op["createSurface"] as JsonObject, allIds);
            CollectComponentIds(op["updateComponents"] as JsonObject, allIds);
        }

        var rename = ComputeIdentifierRenames(allIds);
        if (rename.Count == 0)
        {
            return (operations.Select(op => (JsonObject)op.DeepClone()).ToList(), 0);
        }

        var updated = new List<JsonObject>(operations.Count);
        foreach (var op in operations)
        {
            var clone = (JsonObject)op.DeepClone();
            RenameSurfaceOpComponents(clone["createSurface"] as JsonObject, rename);
            RenameSurfaceOpComponents(clone["updateComponents"] as JsonObject, rename);
            updated.Add(clone);
        }

        return (updated, rename.Count);
    }

    public static Dictionary<string, string> ComputeIdentifierRenames(IEnumerable<string> ids)
    {
        var distinct = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var id in ids)
        {
            if (seen.Add(id))
            {
                distinct.Add(id);
                if (IdentifierRegex().IsMatch(id))
                {
                    taken.Add(id);
                }
            }
        }

        var rename = new Dictionary<string, string>(StringComparer.Ordinal);
        var suffix = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var id in distinct)
        {
            if (IdentifierRegex().IsMatch(id))
            {
                continue;
            }

            var baseName = NonWordRegex().Replace(id, "_");
            if (baseName.Length == 0 || !IdentifierStartRegex().IsMatch(baseName))
            {
                baseName = "_" + baseName;
            }

            var next = baseName;
            if (taken.Contains(next))
            {
                var n = suffix.TryGetValue(baseName, out var existing) ? existing : 2;
                while (taken.Contains($"{baseName}_{n}"))
                {
                    n++;
                }

                suffix[baseName] = n + 1;
                next = $"{baseName}_{n}";
            }

            taken.Add(next);
            rename[id] = next;
        }

        return rename;
    }

    private void RenameSurfaceOpComponents(JsonObject? payload, Dictionary<string, string> rename)
    {
        if (payload?["components"] is not JsonArray components)
        {
            return;
        }

        foreach (var item in components)
        {
            if (item is not JsonObject comp)
            {
                continue;
            }

            if (comp["id"] is JsonValue idVal &&
                idVal.TryGetValue<string>(out var oldId) &&
                rename.TryGetValue(oldId, out var newId))
            {
                comp["id"] = newId;
            }

            var type = comp["component"]?.GetValue<string>();
            if (string.IsNullOrEmpty(type) || !Catalog.ComponentRefMap.TryGetValue(type, out var spec))
            {
                continue;
            }

            foreach (var propName in spec.SingleRefs)
            {
                if (comp.TryGetPropertyValue(propName, out var node) && node is not null)
                {
                    RenameRefNode(comp, propName, node, rename);
                }
            }

            foreach (var propName in spec.ListRefs)
            {
                if (!comp.TryGetPropertyValue(propName, out var node) || node is null)
                {
                    continue;
                }

                if (spec.ObjectArrayChildFields.TryGetValue(propName, out var arrFields) && node is JsonArray objArr)
                {
                    foreach (var elem in objArr)
                    {
                        if (elem is not JsonObject elemObj) continue;
                        foreach (var field in arrFields)
                        {
                            if (elemObj.TryGetPropertyValue(field, out var fNode) && fNode is not null)
                            {
                                RenameRefNode(elemObj, field, fNode, rename);
                            }
                        }
                    }
                }
                else if (spec.NestedObjectChildFields.TryGetValue(propName, out var objFields) && node is JsonObject nestedObj)
                {
                    foreach (var field in objFields)
                    {
                        if (nestedObj.TryGetPropertyValue(field, out var fNode) && fNode is not null)
                        {
                            RenameRefNode(nestedObj, field, fNode, rename);
                        }
                    }
                }
                else
                {
                    RenameRefNode(comp, propName, node, rename);
                }
            }
        }
    }

    private static void RenameRefNode(
        JsonObject parent,
        string propertyName,
        JsonNode node,
        Dictionary<string, string> rename)
    {
        if (node is JsonValue sv && sv.TryGetValue<string>(out var strVal) && rename.TryGetValue(strVal, out var mapped))
        {
            parent[propertyName] = mapped;
        }
        else if (node is JsonArray arr)
        {
            for (var i = 0; i < arr.Count; i++)
            {
                if (arr[i] is JsonValue isv &&
                    isv.TryGetValue<string>(out var itemStr) &&
                    rename.TryGetValue(itemStr, out var itemMapped))
                {
                    arr[i] = itemMapped;
                }
                else if (arr[i] is JsonObject itemObj)
                {
                    RenameObjectRefFields(itemObj, rename);
                }
            }
        }
        else if (node is JsonObject obj)
        {
            RenameObjectRefFields(obj, rename);
        }
    }

    private static void RenameObjectRefFields(JsonObject obj, Dictionary<string, string> rename)
    {
        foreach (var key in new[] { ComponentRefSpec.ComponentIdKey, ComponentRefSpec.ChildKey })
        {
            if (obj[key] is JsonValue kv &&
                kv.TryGetValue<string>(out var oldVal) &&
                rename.TryGetValue(oldVal, out var mapped))
            {
                obj[key] = mapped;
            }
        }

        if (obj["explicitList"] is JsonArray expArr)
        {
            for (var i = 0; i < expArr.Count; i++)
            {
                if (expArr[i] is JsonValue ev &&
                    ev.TryGetValue<string>(out var oldVal) &&
                    rename.TryGetValue(oldVal, out var mapped))
                {
                    expArr[i] = mapped;
                }
            }
        }

        if (obj["template"] is JsonObject tmplObj &&
            tmplObj[ComponentRefSpec.ComponentIdKey] is JsonValue tv &&
            tv.TryGetValue<string>(out var oldTmpl) &&
            rename.TryGetValue(oldTmpl, out var mappedTmpl))
        {
            tmplObj[ComponentRefSpec.ComponentIdKey] = mappedTmpl;
        }
    }

    private static void CollectComponentIds(JsonObject? payload, List<string> target)
    {
        if (payload?["components"] is not JsonArray components)
        {
            return;
        }

        foreach (var item in components)
        {
            if (item is JsonObject obj &&
                obj["id"] is JsonValue val &&
                val.TryGetValue<string>(out var id))
            {
                target.Add(id);
            }
        }
    }

    private static string ResolveCatalogPath(string? configuredPath, string contentRootPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            if (!File.Exists(configuredPath))
            {
                throw new FileNotFoundException(
                    $"Configured PLAYGROUND_CATALOG_PATH was not found: '{configuredPath}'.",
                    configuredPath);
            }

            return Path.GetFullPath(configuredPath);
        }

        foreach (var startDir in new[] { contentRootPath, AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            if (string.IsNullOrWhiteSpace(startDir))
            {
                continue;
            }

            var current = new DirectoryInfo(startDir);
            while (current is not null)
            {
                var candidate = Path.Combine([current.FullName, .. RelativeCatalogSegments]);
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                current = current.Parent;
            }
        }

        throw new FileNotFoundException(
            "Could not locate CopilotKit Playground's inference-catalog.json. " +
            "Initialize the CopilotKit submodule (./scripts/Update-CopilotKitSubmodule.ps1) or set PLAYGROUND_CATALOG_PATH.");
    }

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex IdentifierRegex();

    [GeneratedRegex(@"^[A-Za-z_]")]
    private static partial Regex IdentifierStartRegex();

    [GeneratedRegex(@"\W")]
    private static partial Regex NonWordRegex();
}
