using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.CatalogTransformers;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Expands composite A2UI macro components into standard A2UI primitive component subtrees.
/// </summary>
/// <remarks>
/// Acts as both a catalog and message transformer matching upstream <c>MacroExpander</c>:
/// <list type="number">
///   <item><see cref="TransformCatalogs"/>: Transforms transport catalogs into inference catalogs
///     (augmenting a single catalog in v0.9 or appending a standalone macro sidecar catalog in v1.0).</item>
///   <item><see cref="TransformToInferenceCatalog"/>: Augments a single base catalog in place with macro schemas.</item>
///   <item><see cref="ToCatalog"/>: Exports a standalone sidecar catalog containing exclusively the registered macros.</item>
///   <item><see cref="TransformToTransport"/>: Lowers outbound inference messages by expanding macro components
///     into flat primitive subtrees closed over registered <c>baseCatalogs</c>.</item>
///   <item><see cref="TransformToInference"/>: Identity pass-through for transport messages.</item>
/// </list>
/// </remarks>
public sealed class MacroExpander
{
    /// <summary>Default catalog identifier used when exporting macros as a standalone v1.0 sidecar catalog.</summary>
    public const string DefaultMacroCatalogId = "https://a2ui.org/catalogs/macros";
    private const int MaxTrackedSurfaces = 256;
    private const int DefaultMaxDepth = 16;

    private readonly List<MacroDefinition> _macros = [];
    private readonly Dictionary<string, MacroDefinition> _macroMap = new(StringComparer.Ordinal);
    private readonly HashSet<string>? _passthroughComponents;
    private readonly Dictionary<string, HashSet<string>> _catalogBaseComponents = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CatalogSchemaHelper> _catalogHelpers = new(StringComparer.Ordinal);
    private readonly List<string> _registeredBaseCatalogIds = [];
    private readonly SurfaceCatalogLru _surfaceCatalogs = new();
    private readonly ILogger<MacroExpander> _logger;

    private MacroVersionFamily? _targetFamily;
    private readonly string? _explicitProtocolVersion;

    /// <summary>Initializes a new <see cref="MacroExpander"/> with macro definitions, optional base catalogs, and error-handling policy.</summary>
    public MacroExpander(
        IEnumerable<MacroDefinition>? macros = null,
        IEnumerable<string>? passthroughComponents = null,
        string? catalogId = null,
        IEnumerable<A2uiCatalog>? baseCatalogs = null,
        string? protocolVersion = null,
        MacroErrorPolicy onError = MacroErrorPolicy.Passthrough,
        ILoggerFactory? loggerFactory = null)
    {
        OnError = onError;
        CatalogId = catalogId;
        _logger = loggerFactory is not null
            ? loggerFactory.CreateLogger<MacroExpander>()
            : NullLogger<MacroExpander>.Instance;

        if (macros is not null)
        {
            foreach (var macro in macros)
            {
                ArgumentNullException.ThrowIfNull(macro);
                _macros.Add(macro);
                _macroMap[macro.Name] = macro;
            }
        }

        string? explicitVersionStr = null;
        if (protocolVersion is not null)
        {
            explicitVersionStr = MacroProtocolHelpers.ToVersionNumber(protocolVersion);
        }

        var detectedFamilies = new HashSet<MacroVersionFamily>();
        foreach (var m in _macros)
        {
            if (m.TargetVersion.HasValue)
            {
                detectedFamilies.Add(m.TargetVersion.Value);
            }
        }

        if (explicitVersionStr is not null)
        {
            detectedFamilies.Add(MacroProtocolHelpers.NormalizeVersionFamily(explicitVersionStr));
        }

        if (detectedFamilies.Count > 1)
        {
            throw new MacroProtocolError(
                "MacroExpander cannot mix A2UI v0.9 and v1.0 macros or protocol versions.");
        }

        _targetFamily = detectedFamilies.Count == 1 ? detectedFamilies.First() : null;
        _explicitProtocolVersion = explicitVersionStr;

        if (_targetFamily == MacroVersionFamily.V10)
        {
            foreach (var m in _macros)
            {
                MacroProtocolHelpers.ValidateV10MacroName(m.Name);
            }
        }

        _passthroughComponents = passthroughComponents is not null
            ? new HashSet<string>(passthroughComponents, StringComparer.Ordinal)
            : null;

        if (catalogId is not null)
        {
            _catalogBaseComponents[catalogId] = new HashSet<string>(StringComparer.Ordinal);
        }

        if (baseCatalogs is not null)
        {
            foreach (var catalog in baseCatalogs)
            {
                RegisterCatalog(catalog);
            }
        }
    }

    /// <summary>Gets the registered macro definitions.</summary>
    public IReadOnlyList<MacroDefinition> Macros => _macros;
    /// <summary>Gets the error-handling policy applied when a macro fails validation or expansion.</summary>
    public MacroErrorPolicy OnError { get; }
    /// <summary>Gets the explicit catalog identifier configured for this expander, if any.</summary>
    public string? CatalogId { get; }
    /// <summary>Gets the optional set of non-macro component names allowed through without expansion.</summary>
    public IReadOnlySet<string>? PassthroughComponents => _passthroughComponents;

    /// <summary>Returns the catalog ID used for standalone sidecar macro schemas.</summary>
    public string MacroCatalogId => CatalogId ?? DefaultMacroCatalogId;

    /// <summary>Adapts this expander as a single-catalog <see cref="CatalogTransformer"/> for use with <see cref="CatalogConfig"/>.</summary>
    public CatalogTransformer AsCatalogTransformer() => new MacroCatalogTransformerAdapter(this);

    /// <summary>Registers a base catalog's primitive component names for mixed-catalog scoping.</summary>
    public void RegisterCatalog(A2uiCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (!string.IsNullOrEmpty(catalog.ProtocolVersion))
        {
            var catFamily = MacroProtocolHelpers.NormalizeVersionFamily(catalog.ProtocolVersion);
            if (_targetFamily.HasValue && _targetFamily.Value != catFamily)
            {
                throw new MacroProtocolError(
                    $"Cannot register v{catalog.ProtocolVersion} catalog with v{MacroProtocolHelpers.FamilyDisplay(_targetFamily.Value)} MacroExpander.");
            }

            if (!_targetFamily.HasValue)
            {
                if (catFamily == MacroVersionFamily.V10)
                {
                    foreach (var m in _macros)
                    {
                        MacroProtocolHelpers.ValidateV10MacroName(m.Name);
                    }
                }
                _targetFamily = catFamily;
            }
        }

        RegisterBaseComponents(catalog);
    }

    /// <summary>Transforms transport catalogs into inference catalogs for prompt generation and parsing.</summary>
    public IReadOnlyList<A2uiCatalog> TransformCatalogs(IEnumerable<A2uiCatalog> catalogs)
    {
        ArgumentNullException.ThrowIfNull(catalogs);
        var catalogList = catalogs.ToList();
        foreach (var catalog in catalogList)
        {
            RegisterCatalog(catalog);
        }

        if (catalogList.Count == 0)
        {
            return _macros.Count > 0 ? [ToCatalog()] : [];
        }

        if (_targetFamily == MacroVersionFamily.V10)
        {
            var hasMatchingCatalogId = CatalogId is not null
                && catalogList.Any(c => string.Equals(c.CatalogId, CatalogId, StringComparison.Ordinal));
            var pruner = _passthroughComponents is not null
                ? new ComponentPruningTransformer(_passthroughComponents.OrderBy(x => x, StringComparer.Ordinal))
                : null;

            var result = new List<A2uiCatalog>(catalogList.Count + 1);
            foreach (var c in catalogList)
            {
                if (hasMatchingCatalogId && string.Equals(c.CatalogId, CatalogId, StringComparison.Ordinal))
                {
                    result.Add(TransformToInferenceCatalog(c));
                }
                else if (pruner is not null)
                {
                    result.Add(pruner.Transform(c));
                }
                else
                {
                    result.Add(c);
                }
            }

            if (!hasMatchingCatalogId && _macros.Count > 0)
            {
                result.Add(ToCatalog());
            }

            return result;
        }

        return catalogList.Count != 1
            ? throw new A2uiCatalogError("A2UI v0.9 supports only a single catalog per surface.")
            : [TransformToInferenceCatalog(catalogList[0])];
    }

    /// <summary>Derives an authoring/inference catalog by augmenting <paramref name="baseCatalog"/> with macro schemas.</summary>
    public A2uiCatalog TransformToInferenceCatalog(A2uiCatalog baseCatalog)
    {
        ArgumentNullException.ThrowIfNull(baseCatalog);

        MacroVersionFamily? baseFamily = !string.IsNullOrEmpty(baseCatalog.ProtocolVersion)
            ? MacroProtocolHelpers.NormalizeVersionFamily(baseCatalog.ProtocolVersion)
            : null;

        if (_targetFamily.HasValue && baseFamily.HasValue && _targetFamily.Value != baseFamily.Value)
        {
            throw new MacroProtocolError(
                $"Cannot augment v{baseCatalog.ProtocolVersion} catalog with v{MacroProtocolHelpers.FamilyDisplay(_targetFamily.Value)} macros.");
        }

        var isV10 = baseFamily == MacroVersionFamily.V10;
        if (isV10)
        {
            foreach (var m in _macros)
            {
                MacroProtocolHelpers.ValidateV10MacroName(m.Name);
            }
        }

        var schemaCopy = baseCatalog.ToJson();
        var compsMap = schemaCopy[A2uiConstants.CatalogComponentsKey] is JsonObject existingComps
            ? (JsonObject)existingComps.DeepClone()
            : [];

        var defsMap = schemaCopy["$defs"] is JsonObject existingDefs
            ? (JsonObject)existingDefs.DeepClone()
            : null;
        if (defsMap is not null)
        {
            schemaCopy["$defs"] = defsMap;
        }

        var anyComp = defsMap?["anyComponent"] as JsonObject;
        var wasEmptyNot = anyComp is not null
            && anyComp.Count == 1
            && anyComp["not"] is JsonObject notObj
            && notObj.Count == 0;

        List<JsonObject>? anyCompRefs = null;
        if (anyComp?["oneOf"] is JsonArray oneOfArr)
        {
            anyCompRefs = [.. oneOfArr
                .OfType<JsonObject>()
                .Select(o => (JsonObject)o.DeepClone())];
        }
        else if (wasEmptyNot && _macros.Count > 0 && defsMap is not null)
        {
            anyCompRefs = [];
        }

        // Filter base catalog components if passthroughComponents is specified
        if (_passthroughComponents is not null)
        {
            var prunedBaseNames = compsMap
                .Select(kv => kv.Key)
                .Where(name => !_passthroughComponents.Contains(name))
                .ToHashSet(StringComparer.Ordinal);

            foreach (var name in prunedBaseNames)
            {
                compsMap.Remove(name);
            }

            anyCompRefs?.RemoveAll(r =>
                {
                    var refStr = r["$ref"]?.GetValue<string>() ?? string.Empty;
                    return prunedBaseNames.Any(name => refStr.EndsWith($"/{name}", StringComparison.Ordinal));
                });
        }

        foreach (var macro in _macros)
        {
            if (compsMap.ContainsKey(macro.Name))
            {
                throw new A2uiCatalogError(
                    $"Macro component '{macro.Name}' collides with an existing component in the base catalog.");
            }

            compsMap[macro.Name] = macro.ToJsonSchema(
                includeComponentConst: isV10,
                useV10: isV10);

            var expectedRef = $"#/{A2uiConstants.CatalogComponentsKey}/{macro.Name}";
            if (anyCompRefs is not null
                && !anyCompRefs.Any(r => string.Equals(r["$ref"]?.GetValue<string>(), expectedRef, StringComparison.Ordinal)))
            {
                anyCompRefs.Add(new JsonObject { ["$ref"] = expectedRef });
            }
        }

        if (defsMap is not null && anyCompRefs is not null)
        {
            if (anyCompRefs.Count > 0)
            {
                var oneOf = new JsonArray();
                foreach (var r in anyCompRefs)
                {
                    oneOf.Add((JsonNode)r);
                }

                var updatedAnyComp = new JsonObject { ["oneOf"] = oneOf };
                if (isV10 || (anyComp is not null && anyComp.ContainsKey("discriminator")))
                {
                    updatedAnyComp["discriminator"] = anyComp?["discriminator"] is JsonNode disc
                        ? disc.DeepClone()
                        : new JsonObject { ["propertyName"] = "component" };
                }

                defsMap["anyComponent"] = updatedAnyComp;
            }
            else
            {
                defsMap["anyComponent"] = new JsonObject { ["not"] = new JsonObject() };
            }
        }

        RegisterBaseComponents(baseCatalog);

        schemaCopy[A2uiConstants.CatalogComponentsKey] = compsMap;
        return A2uiCatalog.FromJson(
            schemaCopy,
            protocolVersion: baseCatalog.ProtocolVersion,
            catalogId: baseCatalog.CatalogId);
    }

    /// <summary>Exports a standalone catalog containing exclusively the registered macro component schemas.</summary>
    public A2uiCatalog ToCatalog()
    {
        var version = _explicitProtocolVersion
            ?? (_targetFamily == MacroVersionFamily.V10
                ? A2uiVersion.V10.CanonicalValue()
                : A2uiVersion.V091.CanonicalValue());

        var isV10 = MacroProtocolHelpers.NormalizeVersionFamily(version) == MacroVersionFamily.V10;
        if (isV10)
        {
            foreach (var m in _macros)
            {
                MacroProtocolHelpers.ValidateV10MacroName(m.Name);
            }
        }

        var catalogId = MacroCatalogId;
        var components = new JsonObject();
        var anyCompRefs = new JsonArray();

        foreach (var macro in _macros)
        {
            components[macro.Name] = macro.ToJsonSchema(
                includeComponentConst: isV10,
                useV10: isV10);
            anyCompRefs.Add((JsonNode)new JsonObject { ["$ref"] = $"#/{A2uiConstants.CatalogComponentsKey}/{macro.Name}" });
        }

        JsonObject defs;
        if (isV10)
        {
            var anyCompDef = anyCompRefs.Count > 0
                ? new JsonObject
                {
                    ["oneOf"] = anyCompRefs,
                    ["discriminator"] = new JsonObject { ["propertyName"] = "component" },
                }
                : new JsonObject { ["not"] = new JsonObject() };

            defs = new JsonObject
            {
                ["anyComponent"] = anyCompDef,
                ["anyFunction"] = new JsonObject { ["not"] = new JsonObject() },
            };
        }
        else
        {
            defs = new JsonObject
            {
                ["anyComponent"] = anyCompRefs.Count > 0
                    ? new JsonObject { ["oneOf"] = anyCompRefs }
                    : new JsonObject { ["not"] = new JsonObject() },
            };
        }

        var schema = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["protocolVersion"] = version,
            ["catalogId"] = catalogId,
            ["title"] = "A2UI Macros Catalog",
            ["description"] = "Standalone catalog of high-level A2UI macro components.",
            [A2uiConstants.CatalogComponentsKey] = components,
            ["$defs"] = defs,
        };

        return A2uiCatalog.FromJson(
            schema,
            protocolVersion: version,
            catalogId: catalogId);
    }

    /// <summary>
    /// Lowers outbound inference messages by expanding registered macro components into flat primitive subtrees.
    /// </summary>
    public IReadOnlyList<JsonObject> TransformToTransport(
        IEnumerable<JsonObject> messages,
        IReadOnlyDictionary<string, string?>? surfaceCatalogs = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var messageList = messages.ToList();

        if (_macros.Count == 0 && !_targetFamily.HasValue)
        {
            return [.. messageList.Select(m => (JsonObject)m.DeepClone())];
        }

        using var activity = A2uiDiagnostics.ActivitySource.StartActivity("a2ui.macro.expand");
        activity?.SetTag("a2ui.messages.count", messageList.Count);
        var startTimestamp = Stopwatch.GetTimestamp();
        var expandedCount = 0;

        try
        {
            var activeSurfaces = surfaceCatalogs is not null
                ? new SurfaceCatalogLru(surfaceCatalogs)
                : _surfaceCatalogs;

            var result = new List<JsonObject>(messageList.Count);

            foreach (var rawMsg in messageList)
            {
                var msg = (JsonObject)rawMsg.DeepClone();
                string? protocolVersion = null;
                if (msg.TryGetPropertyValue("version", out var verNode) && verNode is JsonValue verVal && verVal.GetValueKind() == JsonValueKind.String)
                {
                    var rawVersion = verVal.GetValue<string>();
                    protocolVersion = MacroProtocolHelpers.ToVersionNumber(rawVersion);
                }

                var isV10 = string.Equals(protocolVersion, "1.0", StringComparison.Ordinal);
                if (protocolVersion is not null)
                {
                    var msgFamily = MacroProtocolHelpers.NormalizeVersionFamily(protocolVersion);
                    if (_targetFamily.HasValue && _targetFamily.Value != msgFamily)
                    {
                        throw new MacroProtocolError(
                            $"Cannot lower v{protocolVersion} message envelope with v{MacroProtocolHelpers.FamilyDisplay(_targetFamily.Value)} MacroExpander.");
                    }
                }

                if (_macros.Count == 0)
                {
                    result.Add(msg);
                    continue;
                }

                if (msg["deleteSurface"] is JsonObject deleteSurfaceObj
                    && deleteSurfaceObj["surfaceId"] is JsonValue delSidVal
                    && delSidVal.GetValueKind() == JsonValueKind.String)
                {
                    activeSurfaces.Remove(delSidVal.GetValue<string>());
                }

                foreach (var bodyKey in new[] { "surfaceUpdate", "createSurface", "updateComponents" })
                {
                    if (msg[bodyKey] is not JsonObject body)
                    {
                        continue;
                    }

                    string? surfaceId = body["surfaceId"] is JsonValue sidVal && sidVal.GetValueKind() == JsonValueKind.String
                        ? sidVal.GetValue<string>()
                        : null;

                    if (bodyKey == "createSurface" && surfaceId is not null)
                    {
                        string? rawCid = body["catalogId"] is JsonValue cidVal && cidVal.GetValueKind() == JsonValueKind.String
                            ? cidVal.GetValue<string>()
                            : null;

                        var (infCid, transCid) = ResolveSurfaceCatalogPair(rawCid, isV10, rewriteCreateSurface: true);
                        var normalizedRaw = !string.IsNullOrEmpty(rawCid) ? rawCid : null;
                        if (!string.Equals(transCid, normalizedRaw, StringComparison.Ordinal))
                        {
                            if (transCid is not null)
                            {
                                body["catalogId"] = transCid;
                            }
                            else
                            {
                                body.Remove("catalogId");
                            }
                        }

                        var evicted = activeSurfaces.Set(surfaceId, infCid);
                        if (evicted is not null)
                        {
                            _logger.LogWarning(
                                "Evicted oldest tracked surface {SurfaceId} from MacroExpander (limit={Limit})",
                                evicted,
                                MaxTrackedSurfaces);
                        }
                    }

                    bool surfaceKnown;
                    string? surfaceCatalogId;
                    string? transportSurfaceCatalogId;
                    if (surfaceId is not null && activeSurfaces.TryGetValue(surfaceId, out var trackedCid))
                    {
                        surfaceKnown = true;
                        (surfaceCatalogId, transportSurfaceCatalogId) = ResolveSurfaceCatalogPair(
                            trackedCid,
                            isV10,
                            rewriteCreateSurface: false);
                    }
                    else
                    {
                        surfaceKnown = false;
                        surfaceCatalogId = null;
                        transportSurfaceCatalogId = null;
                    }

                    if (body["components"] is JsonArray comps && comps.Count > 0)
                    {
                        var compList = comps.ToList();
                        var expansionContext = new ExpansionContext(
                            maxDepth: DefaultMaxDepth,
                            surfaceId: surfaceId,
                            surfaceCatalogId: surfaceCatalogId,
                            transportSurfaceCatalogId: transportSurfaceCatalogId,
                            surfaceKnown: surfaceKnown,
                            protocolVersion: protocolVersion);
                        var expanded = ExpandComponentList(
                            compList,
                            depth: 0,
                            activeMacros: new HashSet<string>(StringComparer.Ordinal),
                            enclosingCatalogId: null,
                            expansionContext);
                        expandedCount += expansionContext.ExpandedCount;

                        var newComps = new JsonArray();
                        foreach (var item in expanded)
                        {
                            newComps.Add(item?.DeepClone());
                        }
                        body["components"] = newComps;
                    }
                }

                result.Add(msg);
            }

            var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
            activity?.SetTag("a2ui.macro.expansions", expandedCount);
            A2uiDiagnostics.MacroExpandDurationMs.Record(elapsedMs);
            return result;
        }
        catch (Exception ex)
        {
            A2uiDiagnostics.RecordError(activity, ex);
            throw;
        }
    }

    /// <summary>Lifts transport messages to inference level (safe identity pass-through).</summary>
    public IReadOnlyList<JsonObject> TransformToInference(IEnumerable<JsonObject> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        return [.. messages.Select(m => (JsonObject)m.DeepClone())];
    }

    private void RegisterBaseComponents(A2uiCatalog catalog)
    {
        if (string.IsNullOrEmpty(catalog.CatalogId))
        {
            return;
        }

        var schema = catalog.ToJson();
        if (schema[A2uiConstants.CatalogComponentsKey] is JsonObject compsMap)
        {
            _catalogBaseComponents[catalog.CatalogId] = compsMap
                .Select(kv => kv.Key)
                .ToHashSet(StringComparer.Ordinal);

            try
            {
                _catalogHelpers[catalog.CatalogId] = new CatalogSchemaHelper(catalog);
            }
            catch
            {
                // Best-effort helper indexing for custom envelope property detection.
            }

            if (!_registeredBaseCatalogIds.Contains(catalog.CatalogId))
            {
                _registeredBaseCatalogIds.Add(catalog.CatalogId);
            }
        }
    }

    private bool IsPureMacroSidecarId(string? cid) =>
        !string.IsNullOrEmpty(cid)
        && string.Equals(cid, MacroCatalogId, StringComparison.Ordinal)
        && !_registeredBaseCatalogIds.Contains(cid);

    private (string? InferenceCatalogId, string? TransportCatalogId) ResolveSurfaceCatalogPair(
        string? cid,
        bool isV10,
        bool rewriteCreateSurface)
    {
        var normCid = !string.IsNullOrEmpty(cid) ? cid : null;
        if (isV10 && IsPureMacroSidecarId(normCid))
        {
            if (_registeredBaseCatalogIds.Count == 0)
            {
                return rewriteCreateSurface
                    ? throw new A2uiCatalogError(
                        $"Surface default catalogId '{normCid}' is a standalone macro catalog, and no baseCatalogs are registered on MacroExpander to resolve a transport catalog.")
                    : ((string? InferenceCatalogId, string? TransportCatalogId))(normCid, null);
            }

            if (_registeredBaseCatalogIds.Count == 1)
            {
                return (normCid, _registeredBaseCatalogIds[0]);
            }

            return (normCid, null);
        }

        return (normCid, normCid);
    }

    private bool InheritsEnclosingCatalog(
        string componentName,
        int depth,
        string? enclosingCatalogId,
        string? surfaceCatalogId,
        HashSet<string> activeMacros)
    {
        if (depth == 0 || enclosingCatalogId is null)
        {
            return false;
        }

        if (surfaceCatalogId is not null
            && !string.Equals(surfaceCatalogId, enclosingCatalogId, StringComparison.Ordinal)
            && !string.Equals(surfaceCatalogId, MacroCatalogId, StringComparison.Ordinal)
            && !_catalogBaseComponents.ContainsKey(surfaceCatalogId))
        {
            return false;
        }

        if (_catalogBaseComponents.Values.Any(comps => comps.Contains(componentName)))
        {
            return false;
        }

        return !activeMacros.Contains(componentName) || _catalogBaseComponents.Values.Any(comps => comps.Count > 0);
    }

    private List<JsonNode?> ExpandComponentList(
        List<JsonNode?> components,
        int depth,
        HashSet<string> activeMacros,
        string? enclosingCatalogId,
        ExpansionContext context)
    {
        if (depth > context.MaxDepth)
        {
            throw new A2uiRecursionError(
                $"Macro expansion exceeded maximum recursion depth of {context.MaxDepth}.");
        }

        var expanded = new List<JsonNode?>(components.Count);

        foreach (var node in components)
        {
            if (node is not JsonObject comp)
            {
                expanded.Add(node);
                continue;
            }

            var compName = GetStringPropertyOrNull(comp, "component");
            if (compName is null)
            {
                expanded.Add(comp);
                continue;
            }

            var compId = GetStringPropertyOrNull(comp, "id");
            var resolved = TryResolveExpandableMacro(
                comp,
                compName,
                compId,
                depth,
                activeMacros,
                enclosingCatalogId,
                context);

            if (resolved is null)
            {
                expanded.Add(comp);
                continue;
            }

            ExpandSingleMacro(
                comp,
                compName,
                compId,
                resolved.Value.Meta,
                resolved.Value.EffectiveCatalogId,
                depth,
                activeMacros,
                context,
                expanded);
        }

        return expanded;
    }

    private (MacroDefinition Meta, string? EffectiveCatalogId)? TryResolveExpandableMacro(
        JsonObject comp,
        string compName,
        string? compId,
        int depth,
        HashSet<string> activeMacros,
        string? enclosingCatalogId,
        ExpansionContext context)
    {
        if (!_macroMap.TryGetValue(compName, out var meta))
        {
            return null;
        }

        var rawCidNode = ComponentEnvelope.GetEnvelopeValue(comp, "catalogId", context.IsV10, meta.ParameterNames);
        if (!TryResolveEffectiveCatalogId(
            compName,
            compId,
            rawCidNode,
            depth,
            activeMacros,
            enclosingCatalogId,
            context,
            out var effectiveCatalogId))
        {
            return null;
        }

        if (depth > 0 && rawCidNode is null && _catalogBaseComponents.Values.Any(c => c.Contains(compName)))
        {
            return null;
        }

        if (activeMacros.Contains(compName) &&
            IsActiveMacroBasePrimitive(compName, effectiveCatalogId, enclosingCatalogId, rawCidNode))
        {
            return null;
        }

        if (!MatchesMacroCatalogScope(compName, compId, depth, effectiveCatalogId, rawCidNode, context))
        {
            return null;
        }

        return (meta, effectiveCatalogId);
    }

    private bool TryResolveEffectiveCatalogId(
        string compName,
        string? compId,
        JsonNode? rawCidNode,
        int depth,
        HashSet<string> activeMacros,
        string? enclosingCatalogId,
        ExpansionContext context,
        out string? effectiveCatalogId)
    {
        if (rawCidNode is not null)
        {
            if (rawCidNode is not JsonValue rawCidVal
                || rawCidVal.GetValueKind() != JsonValueKind.String
                || string.IsNullOrEmpty(rawCidVal.GetValue<string>()))
            {
                _logger.LogWarning(
                    "Skipping macro {MacroName} on component {ComponentId}: invalid catalogId {RawCatalogId}",
                    compName,
                    compId,
                    rawCidNode.ToJsonString());
                effectiveCatalogId = null;
                return false;
            }

            effectiveCatalogId = rawCidVal.GetValue<string>();
            return true;
        }

        effectiveCatalogId = InheritsEnclosingCatalog(compName, depth, enclosingCatalogId, context.SurfaceCatalogId, activeMacros)
            ? enclosingCatalogId
            : context.SurfaceCatalogId;
        return true;
    }

    private bool IsActiveMacroBasePrimitive(
        string compName,
        string? effectiveCatalogId,
        string? enclosingCatalogId,
        JsonNode? rawCidNode) =>
        !string.Equals(effectiveCatalogId, enclosingCatalogId, StringComparison.Ordinal)
        || (effectiveCatalogId is not null
            && _catalogBaseComponents.TryGetValue(effectiveCatalogId, out var effComps)
            && effComps.Contains(compName))
        || (rawCidNode is null
            && _catalogBaseComponents.Values.Any(c => c.Contains(compName)));

    private bool MatchesMacroCatalogScope(
        string compName,
        string? compId,
        int depth,
        string? effectiveCatalogId,
        JsonNode? rawCidNode,
        ExpansionContext context)
    {
        if (CatalogId is not null)
        {
            if (string.Equals(effectiveCatalogId, CatalogId, StringComparison.Ordinal))
            {
                return true;
            }

            if (rawCidNode is null && !context.SurfaceKnown && depth == 0)
            {
                _logger.LogDebug(
                    "Skipping scoped macro {MacroName} on component {ComponentId}: surface {SurfaceId} has no known catalogId (expected {ExpectedCatalogId})",
                    compName,
                    compId,
                    context.SurfaceId,
                    CatalogId);
            }

            return false;
        }

        if (_catalogBaseComponents.Count > 0 && effectiveCatalogId is not null)
        {
            if (!_catalogBaseComponents.ContainsKey(effectiveCatalogId)
                && !string.Equals(effectiveCatalogId, MacroCatalogId, StringComparison.Ordinal))
            {
                return false;
            }

            if (_catalogBaseComponents.TryGetValue(effectiveCatalogId, out var baseComps)
                && baseComps.Contains(compName)
                && (_passthroughComponents is null || _passthroughComponents.Contains(compName)))
            {
                return false;
            }
        }

        return true;
    }

    private void ExpandSingleMacro(
        JsonObject comp,
        string compName,
        string? compId,
        MacroDefinition meta,
        string? effectiveCatalogId,
        int depth,
        HashSet<string> activeMacros,
        ExpansionContext context,
        List<JsonNode?> expanded)
    {
        var rawParams = ExtractMacroParameters(comp, meta, context.IsV10);

        try
        {
            var expandedMacro = ExecuteMacro(meta, rawParams, compId, context.ProtocolVersion);
            ApplyEnvelopeFields(comp, meta.ParameterNames, expandedMacro, compId, context.IsV10);

            var nextActive = new HashSet<string>(activeMacros, StringComparer.Ordinal) { compName };
            var expandedSub = ExpandComponentList(
                [.. expandedMacro.Cast<JsonNode?>()],
                depth: depth + 1,
                activeMacros: nextActive,
                enclosingCatalogId: effectiveCatalogId ?? CatalogId,
                context);

            if (depth == 0)
            {
                StampLoweredPrimitives(
                    expandedSub,
                    surfaceId: context.SurfaceId,
                    transportSurfaceCatalogId: context.TransportSurfaceCatalogId,
                    surfaceKnown: context.SurfaceKnown,
                    isV10: context.IsV10);
            }

            context.ExpandedCount++;
            A2uiLogMessages.MacroExpanded(_logger, compName, compId, expandedSub.Count);
            A2uiDiagnostics.MacroExpansions.Add(
                1,
                new KeyValuePair<string, object?>("a2ui.macro.name", compName),
                new KeyValuePair<string, object?>("a2ui.result", "ok"));
            expanded.AddRange(expandedSub);
        }
        catch (Exception ex) when (ex is A2uiRecursionError or MacroProtocolError or A2uiCatalogError)
        {
            throw;
        }
        catch (StackOverflowException)
        {
            throw new A2uiRecursionError(
                $"Macro expansion exceeded maximum recursion depth of {context.MaxDepth}.");
        }
        catch (Exception ex)
        {
            if (HandleMacroExpansionError(comp, compName, compId, ex, expanded))
            {
                throw;
            }
        }
    }

    private bool HandleMacroExpansionError(
        JsonObject comp,
        string compName,
        string? compId,
        Exception ex,
        List<JsonNode?> expanded)
    {
        A2uiDiagnostics.MacroExpansions.Add(
            1,
            new KeyValuePair<string, object?>("a2ui.macro.name", compName),
            new KeyValuePair<string, object?>("a2ui.result", "error"));
        A2uiLogMessages.MacroExpansionFailed(
            _logger,
            compName,
            compId,
            OnError.ToString().ToLowerInvariant(),
            ex.Message);

        if (OnError == MacroErrorPolicy.Raise)
        {
            if (ex is A2uiValidationError)
            {
                return true;
            }

            throw new A2uiValidationError(
                $"Failed to expand macro '{compName}' (id='{compId}'): {ex.Message}",
                innerException: ex);
        }

        expanded.Add(comp);
        return false;
    }

    private static string? GetStringPropertyOrNull(JsonObject obj, string propertyName) =>
        obj[propertyName] is JsonValue val && val.GetValueKind() == JsonValueKind.String
            ? val.GetValue<string>()
            : null;

    private sealed class ExpansionContext(
        int maxDepth,
        string? surfaceId,
        string? surfaceCatalogId,
        string? transportSurfaceCatalogId,
        bool surfaceKnown,
        string? protocolVersion)
    {
        public int MaxDepth { get; } = maxDepth;
        public string? SurfaceId { get; } = surfaceId;
        public string? SurfaceCatalogId { get; } = surfaceCatalogId;
        public string? TransportSurfaceCatalogId { get; } = transportSurfaceCatalogId;
        public bool SurfaceKnown { get; } = surfaceKnown;
        public string? ProtocolVersion { get; } = protocolVersion;
        public bool IsV10 { get; } = string.Equals(protocolVersion, "1.0", StringComparison.Ordinal);
        public int ExpandedCount { get; set; }
    }

    private static Dictionary<string, JsonNode?> ExtractMacroParameters(
        JsonObject comp,
        MacroDefinition meta,
        bool isV10)
    {
        var result = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        var paramNames = meta.ParameterNames;

        if (!paramNames.Contains("parameters") && comp["parameters"] is JsonObject nestedParams)
        {
            foreach (var (k, v) in nestedParams)
            {
                result[k] = v;
            }

            foreach (var envKey in ComponentEnvelope.EnvelopeMixinNames)
            {
                if (paramNames.Contains(envKey)
                    && comp.TryGetPropertyValue(envKey, out var envVal)
                    && envVal is not null
                    && !result.ContainsKey(envKey))
                {
                    result[envKey] = envVal;
                }
            }

            return result;
        }

        foreach (var (k, v) in comp)
        {
            if (k is "component" or "id")
            {
                continue;
            }
            if (k == "parameters" && !paramNames.Contains("parameters"))
            {
                continue;
            }
            if (ComponentEnvelope.IsEnvelopeMixinKey(k, isV10, paramNames))
            {
                continue;
            }

            result[k] = v;
        }

        return result;
    }

    private List<JsonObject> ExecuteMacro(
        MacroDefinition meta,
        Dictionary<string, JsonNode?> rawArgs,
        string? instanceId,
        string? protocolVersion)
    {
        MacroVersionFamily? envFamily = protocolVersion is not null
            ? MacroProtocolHelpers.NormalizeVersionFamily(protocolVersion)
            : _targetFamily;

        if (meta.TargetVersion.HasValue && envFamily.HasValue && meta.TargetVersion.Value != envFamily.Value)
        {
            throw new MacroProtocolError(
                $"Cannot expand v{MacroProtocolHelpers.FamilyDisplay(meta.TargetVersion.Value)} macro '{meta.Name}' under A2UI protocol {protocolVersion ?? MacroProtocolHelpers.FamilyDisplay(envFamily.Value)}.");
        }

        var effectiveFamily = meta.TargetVersion ?? envFamily;
        var useV10 = effectiveFamily == MacroVersionFamily.V10;

        // Validate no undeclared non-envelope properties were passed
        foreach (var argName in rawArgs.Keys)
        {
            if (!meta.ParameterMap.ContainsKey(argName))
            {
                throw new A2uiValidationError(
                    $"Macro '{meta.Name}' received unexpected parameter '{argName}'.");
            }
        }

        // Coerce arguments & apply defaults / required checks
        var coercedArgs = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var param in meta.Parameters)
        {
            if (rawArgs.TryGetValue(param.Name, out var rawVal))
            {
                coercedArgs[param.Name] = MacroCoercion.Coerce(rawVal, param, useV10, meta.Name);
            }
            else if (param.Required)
            {
                throw new A2uiValidationError(
                    $"Missing required parameter '{param.Name}' for macro '{meta.Name}'.");
            }
            else if (param.DefaultValue is not null)
            {
                coercedArgs[param.Name] = param.DefaultValue;
            }
        }

        var context = new MacroContext(meta.Name, instanceId, coercedArgs, protocolVersion, useV10);
        var rootNode = meta.Expand(context)
            ?? throw new A2uiValidationError($"Macro '{meta.Name}' returned null instead of a MacroNode.");
        var nodeVersions = new HashSet<MacroVersionFamily>();
        MacroFlattener.CollectNodeVersions(rootNode, nodeVersions);
        if (nodeVersions.Count > 1)
        {
            throw new MacroProtocolError(
                $"Macro '{meta.Name}' returned mixed A2UI v0.9 and v1.0 builder nodes.");
        }

        if (effectiveFamily.HasValue && nodeVersions.Count == 1 && !nodeVersions.Contains(effectiveFamily.Value))
        {
            var emitted = nodeVersions.First();
            throw new MacroProtocolError(
                $"Macro '{meta.Name}' returned v{MacroProtocolHelpers.FamilyDisplay(emitted)} builder nodes, expected v{MacroProtocolHelpers.FamilyDisplay(effectiveFamily.Value)}.");
        }

        var effectiveFlattenV10 = useV10 || nodeVersions.Contains(MacroVersionFamily.V10);
        var flattened = MacroFlattener.Flatten(rootNode, rootId: instanceId, useV10: effectiveFlattenV10);

        if (effectiveFlattenV10)
        {
            MacroProtocolHelpers.ValidateV10MacroName(meta.Name);
            foreach (var comp in flattened)
            {
                if (comp["component"] is JsonValue cv && cv.GetValueKind() == JsonValueKind.String)
                {
                    var name = cv.GetValue<string>();
                    if (string.Equals(name.Normalize(NormalizationForm.FormKC), "Surface", StringComparison.Ordinal))
                    {
                        throw new MacroProtocolError(
                            $"Macro '{meta.Name}' emitted reserved component name 'Surface'.");
                    }
                }
            }
        }

        return flattened;
    }

    private static void ApplyEnvelopeFields(
        JsonObject comp,
        IReadOnlySet<string> declaredParams,
        List<JsonObject> expandedMacro,
        string? instanceId,
        bool isV10)
    {
        if (expandedMacro.Count == 0)
        {
            return;
        }

        var rootComp = expandedMacro[^1];
        if (instanceId is not null)
        {
            for (var i = expandedMacro.Count - 1; i >= 0; i--)
            {
                if (expandedMacro[i]["id"] is JsonValue idVal
                    && idVal.GetValueKind() == JsonValueKind.String
                    && string.Equals(idVal.GetValue<string>(), instanceId, StringComparison.Ordinal))
                {
                    rootComp = expandedMacro[i];
                    break;
                }
            }
        }

        JsonNode? ReadEnvelope(string name)
        {
            var key = ComponentEnvelope.EnvelopeReadKey(comp, name, isV10, declaredParams);
            if (key is null || (string.Equals(key, name, StringComparison.Ordinal) && declaredParams.Contains(name)))
            {
                return null;
            }
            return comp[key];
        }

        var a11y = ReadEnvelope("accessibility");
        if (a11y is not null)
        {
            var a11yKey = ComponentEnvelope.EnvelopeKey("accessibility", isV10);
            if (rootComp[a11yKey] is JsonObject existingA11y && a11y is JsonObject incomingA11y)
            {
                var merged = (JsonObject)existingA11y.DeepClone();
                foreach (var (k, v) in incomingA11y)
                {
                    merged[k] = v?.DeepClone();
                }
                rootComp[a11yKey] = merged;
            }
            else
            {
                rootComp[a11yKey] = a11y.DeepClone();
            }
        }

        var checks = ReadEnvelope("checks");
        if (checks is not null)
        {
            var checksKey = ComponentEnvelope.EnvelopeKey("checks", isV10);
            if (rootComp[checksKey] is JsonArray existingChecks && checks is JsonArray incomingChecks)
            {
                var merged = (JsonArray)existingChecks.DeepClone();
                foreach (var item in incomingChecks)
                {
                    merged.Add(item?.DeepClone());
                }
                rootComp[checksKey] = merged;
            }
            else
            {
                rootComp[checksKey] = checks.DeepClone();
            }
        }

        if (!isV10)
        {
            return;
        }

        var meta = ReadEnvelope("metadata");
        if (meta is not null)
        {
            var metaKey = ComponentEnvelope.EnvelopeKey("metadata", true);
            if (rootComp[metaKey] is JsonObject existingMeta && meta is JsonObject incomingMeta)
            {
                var mergedMeta = (JsonObject)existingMeta.DeepClone();
                foreach (var (k, v) in incomingMeta)
                {
                    mergedMeta[k] = v?.DeepClone();
                }

                if (existingMeta["extensions"] is JsonObject existingExt && incomingMeta["extensions"] is JsonObject incomingExt)
                {
                    var mergedExt = (JsonObject)existingExt.DeepClone();
                    foreach (var (k, v) in incomingExt)
                    {
                        mergedExt[k] = v?.DeepClone();
                    }
                    mergedMeta["extensions"] = mergedExt;
                }

                rootComp[metaKey] = mergedMeta;
            }
            else
            {
                rootComp[metaKey] = meta.DeepClone();
            }
        }
    }

    private void StampLoweredPrimitives(
        List<JsonNode?> primitives,
        string? surfaceId,
        string? transportSurfaceCatalogId,
        bool surfaceKnown,
        bool isV10)
    {
        if (!isV10 || !surfaceKnown || _registeredBaseCatalogIds.Count == 0)
        {
            return;
        }

        foreach (var node in primitives)
        {
            if (node is not JsonObject prim)
            {
                continue;
            }

            if (prim["component"] is not JsonValue compVal || compVal.GetValueKind() != JsonValueKind.String)
            {
                continue;
            }

            var pName = compVal.GetValue<string>();
            if (OnError == MacroErrorPolicy.Passthrough
                && _macroMap.ContainsKey(pName)
                && !_registeredBaseCatalogIds.Any(cid => _catalogBaseComponents.TryGetValue(cid, out var set) && set.Contains(pName)))
            {
                continue;
            }

            var owners = _registeredBaseCatalogIds
                .Where(cid => _catalogBaseComponents.TryGetValue(cid, out var set) && set.Contains(pName))
                .ToList();

            HashSet<string>? customProps = null;
            if (owners.Count > 0 && owners.All(cid =>
                _catalogHelpers.TryGetValue(cid, out var helper)
                && helper.CustomEnvelopeProperties.TryGetValue(pName, out var cProps)
                && cProps.Contains("catalogId")))
            {
                customProps = new HashSet<string>(StringComparer.Ordinal) { "catalogId" };
            }

            if (ComponentEnvelope.GetEnvelopeValue(prim, "catalogId", atLeastV10: true, customProps) is not null)
            {
                continue;
            }

            if (transportSurfaceCatalogId is null)
            {
                if (owners.Count == 1)
                {
                    prim["@catalogId"] = owners[0];
                }
                else if (owners.Count > 1)
                {
                    throw new A2uiCatalogError(
                        $"Expanded component '{pName}' has no catalogId on defaultless surface '{surfaceId}' and is defined in multiple base catalogs: [{string.Join(", ", owners)}]. Set CatalogId explicitly on the node.");
                }
                else
                {
                    throw new A2uiCatalogError(
                        $"Expanded component '{pName}' has no catalogId on defaultless surface '{surfaceId}' and is not found in any registered base catalog: [{string.Join(", ", _registeredBaseCatalogIds)}].");
                }
            }
            else if (_registeredBaseCatalogIds.Contains(transportSurfaceCatalogId)
                && !(_catalogBaseComponents.TryGetValue(transportSurfaceCatalogId, out var surfComps) && surfComps.Contains(pName)))
            {
                if (owners.Count == 1)
                {
                    prim["@catalogId"] = owners[0];
                }
                else if (owners.Count > 1)
                {
                    throw new A2uiCatalogError(
                        $"Expanded component '{pName}' has no catalogId on surface '{surfaceId}' (default '{transportSurfaceCatalogId}') and is defined in multiple base catalogs: [{string.Join(", ", owners)}]. Set CatalogId explicitly on the node.");
                }
                else
                {
                    throw new A2uiCatalogError(
                        $"Expanded component '{pName}' has no catalogId on surface '{surfaceId}' (default '{transportSurfaceCatalogId}') and is not found in any registered base catalog: [{string.Join(", ", _registeredBaseCatalogIds)}].");
                }
            }
        }
    }

    private sealed class MacroCatalogTransformerAdapter(MacroExpander expander) : CatalogTransformer
    {
        public override A2uiCatalog Transform(A2uiCatalog catalog) =>
            expander.TransformToInferenceCatalog(catalog);
    }

    private sealed class SurfaceCatalogLru
    {
        private readonly Dictionary<string, LinkedListNode<(string SurfaceId, string? CatalogId)>> _map = new(StringComparer.Ordinal);
        private readonly LinkedList<(string SurfaceId, string? CatalogId)> _order = new();

        public SurfaceCatalogLru()
        {
        }

        public SurfaceCatalogLru(IReadOnlyDictionary<string, string?> initial)
        {
            foreach (var (k, v) in initial)
            {
                Set(k, v);
            }
        }

        public bool TryGetValue(string surfaceId, out string? catalogId)
        {
            if (_map.TryGetValue(surfaceId, out var node))
            {
                catalogId = node.Value.CatalogId;
                return true;
            }
            catalogId = null;
            return false;
        }

        public string? Set(string surfaceId, string? catalogId)
        {
            if (_map.TryGetValue(surfaceId, out var existing))
            {
                _order.Remove(existing);
                existing.Value = (surfaceId, catalogId);
                _order.AddLast(existing);
                return null;
            }

            var node = _order.AddLast((surfaceId, catalogId));
            _map[surfaceId] = node;

            if (_map.Count > MaxTrackedSurfaces && _order.First is not null)
            {
                var oldest = _order.First;
                _order.RemoveFirst();
                _map.Remove(oldest.Value.SurfaceId);
                return oldest.Value.SurfaceId;
            }

            return null;
        }

        public void Remove(string surfaceId)
        {
            if (_map.TryGetValue(surfaceId, out var node))
            {
                _order.Remove(node);
                _map.Remove(surfaceId);
            }
        }
    }
}
