using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.InferenceFormats.Shared;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.Express;

internal sealed class PendingVariableException : Exception
{
    public string VariableName { get; }
    public PendingVariableException(string variableName)
        : base($"Pending variable '{variableName}'")
    {
        VariableName = variableName;
    }
}

internal sealed class SurfaceScope
{
    public string SurfaceId { get; }
    public bool HasSurfaceDirective { get; }
    public bool? SendDataModel { get; }
    public bool IsUpdate { get; }
    public object? Extensions { get; }
    public Dictionary<string, object?> RawSymbols { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, object?> DataPathAssignments { get; } = new(StringComparer.Ordinal);

    public SurfaceScope(
        string surfaceId,
        bool hasSurfaceDirective = false,
        bool? sendDataModel = null,
        bool isUpdate = false,
        object? extensions = null)
    {
        SurfaceId = surfaceId;
        HasSurfaceDirective = hasSurfaceDirective;
        SendDataModel = sendDataModel;
        IsUpdate = isUpdate;
        Extensions = extensions;
    }
}

internal sealed record DeleteSurfaceUnit(string SurfaceId);
internal sealed record StandaloneCallUnit(CallNode Node, SurfaceScope? Scope);

internal sealed record ValueSlot(JsonObject Schema, CatalogSchemaHelper Helper);

internal sealed class CompileContext
{
    public string Version { get; }
    public bool AtLeastV10 => A2uiVersionExtensions.IsAtLeastVersion(Version, "1.0");
    public string CallKey => AtLeastV10 ? "@call" : "call";
    public string PathKey => AtLeastV10 ? "@path" : "path";
    public List<JsonObject> ExtraComponents { get; set; } = [];
    public int InlineCounter { get; set; }
    public int CallCounter { get; set; }
    public JsonObject? ActiveValuePath { get; set; }
    public HashSet<string> Resolving { get; } = new(StringComparer.Ordinal);
    public HashSet<string> ReferencedVars { get; } = new(StringComparer.Ordinal);
    public HashSet<string> UsedIds { get; set; } = new(StringComparer.Ordinal);
    public bool AllowPending { get; set; }

    public CompileContext(string version, bool allowPending = false)
    {
        Version = version;
        AllowPending = allowPending;
    }
}

internal sealed class DepSnap : IEquatable<DepSnap>
{
    public object? Ast { get; }
    public string? CompId { get; }

    public DepSnap(object? ast, string? compId)
    {
        Ast = ast;
        CompId = compId;
    }

    public bool Equals(DepSnap? other) =>
        other is not null &&
        ReferenceEquals(Ast, other.Ast) &&
        string.Equals(CompId, other.CompId, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as DepSnap);
    public override int GetHashCode() => HashCode.Combine(Ast, CompId);
}

internal sealed record CompiledVarCacheEntry(
    object? Ast,
    List<JsonObject> Comps,
    Dictionary<string, DepSnap> Deps,
    int PrevInline,
    int InlineDelta,
    List<string> NewGeneratedIds);

internal sealed record CompiledDataCacheEntry(
    object? Ast,
    JsonNode? Value,
    Dictionary<string, DepSnap> Deps);

internal sealed class ScopeStreamState
{
    public string SurfaceId { get; set; } = "";
    public bool SurfaceCreated { get; set; }
    public Dictionary<string, JsonObject> EmittedComponents { get; }
    public Dictionary<string, JsonNode?> EmittedDataPaths { get; }
    public Dictionary<string, string> VarIds { get; }
    public Dictionary<string, CompiledVarCacheEntry> CompiledCache { get; }
    public Dictionary<string, CompiledDataCacheEntry> DataCache { get; }

    public ScopeStreamState(string surfaceId = "")
    {
        SurfaceId = surfaceId;
        EmittedComponents = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        EmittedDataPaths = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        VarIds = new Dictionary<string, string>(StringComparer.Ordinal);
        CompiledCache = new Dictionary<string, CompiledVarCacheEntry>(StringComparer.Ordinal);
        DataCache = new Dictionary<string, CompiledDataCacheEntry>(StringComparer.Ordinal);
    }

    private ScopeStreamState(
        string surfaceId,
        bool surfaceCreated,
        Dictionary<string, JsonObject> emittedComponents,
        Dictionary<string, JsonNode?> emittedDataPaths,
        Dictionary<string, string> varIds,
        Dictionary<string, CompiledVarCacheEntry> compiledCache,
        Dictionary<string, CompiledDataCacheEntry> dataCache)
    {
        SurfaceId = surfaceId;
        SurfaceCreated = surfaceCreated;
        EmittedComponents = emittedComponents;
        EmittedDataPaths = emittedDataPaths;
        VarIds = varIds;
        CompiledCache = compiledCache;
        DataCache = dataCache;
    }

    public ScopeStreamState Clone() => new(
        SurfaceId,
        SurfaceCreated,
        new Dictionary<string, JsonObject>(EmittedComponents, StringComparer.Ordinal),
        new Dictionary<string, JsonNode?>(EmittedDataPaths, StringComparer.Ordinal),
        new Dictionary<string, string>(VarIds, StringComparer.Ordinal),
        new Dictionary<string, CompiledVarCacheEntry>(CompiledCache, StringComparer.Ordinal),
        new Dictionary<string, CompiledDataCacheEntry>(DataCache, StringComparer.Ordinal));
}

/// <summary>
/// Incremental compilation session for streaming Express DSL responses.
/// </summary>
public sealed class ExpressStreamSession
{
    private readonly ExpressCompiler _compiler;
    private readonly string _defaultSurfaceId;
    private readonly string _version;
    private Dictionary<int, ScopeStreamState> _scopeStates = [];
    private HashSet<int> _emittedUnits = [];
    private string _cachedPrefixText = "";
    private List<StatementNode> _cachedPrefixStatements = [];

    public List<(string SurfaceId, string ComponentId)> SupersededComponents { get; set; } = [];
    public bool HasEmitted { get; private set; }

    public ExpressStreamSession(ExpressCompiler compiler, string defaultSurfaceId = "default", string? version = null)
    {
        _compiler = compiler;
        _defaultSurfaceId = defaultSurfaceId;
        _version = version is not null ? A2uiVersionExtensions.ToProtocolVersion(version).WireValue() : compiler.Version;
    }

    public ExpressStreamSessionSnapshot Snapshot() => new(
        _scopeStates.ToDictionary(kv => kv.Key, kv => kv.Value.Clone()),
        [.. _emittedUnits],
        HasEmitted,
        _cachedPrefixText,
        [.. _cachedPrefixStatements],
        [.. SupersededComponents]);

    public void Restore(ExpressStreamSessionSnapshot snap)
    {
        _scopeStates = snap.ScopeStates.ToDictionary(kv => kv.Key, kv => kv.Value.Clone());
        _emittedUnits = [.. snap.EmittedUnits];
        HasEmitted = snap.HasEmitted;
        _cachedPrefixText = snap.CachedPrefixText;
        _cachedPrefixStatements = [.. snap.CachedPrefixStatements];
        SupersededComponents = [.. snap.SupersededComponents];
    }

    private static bool IsValidPrefixBoundary(string dslText, int prefixLen)
    {
        if (dslText.Length == prefixLen)
            return true;
        if (dslText[prefixLen - 1] is '\n' or ';')
            return true;
        return dslText[prefixLen] is ' ' or '\t' or '\r' or '\n' or ';';
    }

    private List<StatementNode> ParseIncrementalStatements(string dslText, bool cachePrefix)
    {
        List<StatementNode> statements;
        if (!string.IsNullOrEmpty(_cachedPrefixText) &&
            dslText.StartsWith(_cachedPrefixText, StringComparison.Ordinal) &&
            IsValidPrefixBoundary(dslText, _cachedPrefixText.Length))
        {
            var delta = dslText[_cachedPrefixText.Length..];
            if (string.IsNullOrWhiteSpace(delta))
            {
                statements = [.. _cachedPrefixStatements];
            }
            else
            {
                var deltaStmts = ExpressGrammarParser.ParseProgram(ExpressCompiler.NormalizeExpressSource(delta));
                statements = [.. _cachedPrefixStatements, .. deltaStmts];
            }
        }
        else
        {
            statements = ExpressGrammarParser.ParseProgram(ExpressCompiler.NormalizeExpressSource(dslText));
        }

        if (cachePrefix)
        {
            _cachedPrefixText = dslText;
            _cachedPrefixStatements = [.. statements];
        }

        return statements;
    }

    public List<JsonObject> CompileStep(
        string text,
        bool isFinal = false,
        IReadOnlySet<string>? existingSurfaces = null,
        bool cachePrefix = true)
    {
        SupersededComponents = [];
        var ctx = new CompileContext(_version, allowPending: !isFinal);
        if (_compiler.Catalogs.Count > 1 && !ctx.AtLeastV10)
        {
            throw new A2uiCatalogError(
                $"Several catalogs need A2UI v1.0 or later, but the target version is {_version}.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            if (isFinal)
                throw new ExpressUndefinedRootError("root");
            return [];
        }

        var statements = ParseIncrementalStatements(text, cachePrefix);
        var units = _compiler.CollectStatements(statements, _defaultSurfaceId, ctx);
        if (units.Count == 0)
        {
            if (isFinal)
                throw new ExpressUndefinedRootError("root");
            return [];
        }

        var activeSurfaces = existingSurfaces is not null
            ? new HashSet<string>(existingSurfaces, StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        var resultMessages = new List<JsonObject>();
        for (int idx = 0; idx < units.Count; idx++)
        {
            resultMessages.AddRange(CompileUnit(idx, units[idx], ctx, isFinal, activeSurfaces));
        }

        if (ctx.Version is "v0.8" or "0.8")
            return resultMessages.Select(ExpressCompiler.ConvertMessageToV08).ToList();

        return resultMessages;
    }

    private List<JsonObject> CompileUnit(
        int idx,
        object unit,
        CompileContext ctx,
        bool isFinal,
        HashSet<string> activeSurfaces)
    {
        if (unit is DeleteSurfaceUnit delUnit)
        {
            activeSurfaces.Remove(delUnit.SurfaceId);
            if (!_emittedUnits.Add(idx))
                return [];
            HasEmitted = true;
            return
            [
                new JsonObject
                {
                    ["version"] = _version,
                    ["deleteSurface"] = new JsonObject { ["surfaceId"] = delUnit.SurfaceId }
                }
            ];
        }

        if (unit is StandaloneCallUnit callUnit)
        {
            if (_emittedUnits.Contains(idx))
            {
                ctx.CallCounter++;
                return [];
            }
            JsonObject msg;
            try
            {
                msg = _compiler.CompileStandaloneCall(callUnit, ctx);
            }
            catch (PendingVariableException) when (!isFinal)
            {
                return [];
            }
            _emittedUnits.Add(idx);
            HasEmitted = true;
            return [msg];
        }

        var scope = (SurfaceScope)unit;
        if (!_scopeStates.TryGetValue(idx, out var state))
        {
            state = new ScopeStreamState(scope.SurfaceId);
            _scopeStates[idx] = state;
        }
        state.SurfaceId = scope.SurfaceId;
        bool surfaceExists = activeSurfaces.Contains(scope.SurfaceId);
        var messages = CompileScopeDelta(scope, state, ctx, isFinal, surfaceExists);
        if (state.SurfaceCreated || surfaceExists)
            activeSurfaces.Add(scope.SurfaceId);
        return messages;
    }

    private List<JsonObject> CompileScopeDelta(
        SurfaceScope scope,
        ScopeStreamState state,
        CompileContext ctx,
        bool isFinal,
        bool surfaceExists)
    {
        var (compiledComponents, hasPending) = CollectReadyComponents(scope, state, ctx);
        var compiledData = CollectReadyData(scope, state, ctx);
        bool hasRoot = compiledComponents.Any(c => c["id"]?.GetValue<string>() == "root");
        bool needsCreate = !scope.IsUpdate
                           && !state.SurfaceCreated
                           && (!surfaceExists || hasRoot || scope.Extensions is not null);
        if (needsCreate)
        {
            return CompileInitialCreate(scope, state, compiledComponents, compiledData, ctx, isFinal);
        }
        return CompileIncrementalUpdates(
            scope, state, compiledComponents, compiledData, ctx, isFinal, hasPending, surfaceExists);
    }

    private List<JsonObject> CompileInitialCreate(
        SurfaceScope scope,
        ScopeStreamState state,
        List<JsonObject> compiledComponents,
        Dictionary<string, JsonNode?> compiledData,
        CompileContext ctx,
        bool isFinal)
    {
        bool hasRoot = compiledComponents.Any(c => c["id"]?.GetValue<string>() == "root");
        if (!hasRoot)
        {
            if (!isFinal)
                return [];
            if (scope.Extensions is not null)
            {
                throw new ExpressValidationError(
                    "surface() extensions require a surface-creating scope with a root component.");
            }
            if (compiledComponents.Count > 0 || compiledData.Count > 0)
            {
                return CompileIncrementalUpdates(
                    scope, state, compiledComponents, compiledData, ctx,
                    isFinal: true, hasPending: false, surfaceExists: false);
            }
            throw new ExpressUndefinedRootError("root");
        }

        var dataModel = new JsonObject();
        foreach (var (pathName, val) in compiledData)
            ExpressCompiler.SetNestedPath(dataModel, pathName, val);

        List<JsonObject> messages;
        try
        {
            messages = _compiler.BuildCreateMessages(scope, compiledComponents, dataModel, ctx);
        }
        catch (PendingVariableException) when (!isFinal)
        {
            return [];
        }

        foreach (var (pathName, val) in compiledData)
            state.EmittedDataPaths[pathName] = val?.DeepClone();
        foreach (var comp in compiledComponents)
            state.EmittedComponents[comp["id"]!.GetValue<string>()] = (JsonObject)comp.DeepClone();
        state.SurfaceCreated = true;
        HasEmitted = true;
        return messages;
    }

    private List<JsonObject> CompileIncrementalUpdates(
        SurfaceScope scope,
        ScopeStreamState state,
        List<JsonObject> compiledComponents,
        Dictionary<string, JsonNode?> compiledData,
        CompileContext ctx,
        bool isFinal,
        bool hasPending,
        bool surfaceExists)
    {
        var deltaComponents = new List<JsonObject>();
        foreach (var c in compiledComponents)
        {
            var cid = c["id"]!.GetValue<string>();
            if (!state.EmittedComponents.TryGetValue(cid, out var prevComp) || !JsonNode.DeepEquals(prevComp, c))
            {
                state.EmittedComponents[cid] = (JsonObject)c.DeepClone();
                deltaComponents.Add(c);
            }
        }

        var dataUpdates = BuildDataUpdates(scope, state, compiledData, ctx);
        if (isFinal && state.EmittedComponents.Count == 0 && state.EmittedDataPaths.Count == 0 && !hasPending)
            throw new ExpressUndefinedRootError("root");

        var messages = new List<JsonObject>();
        if (deltaComponents.Count > 0)
        {
            if (!isFinal && !scope.HasSurfaceDirective && !state.SurfaceCreated && !surfaceExists)
                throw new ExpressUndefinedRootError("root");

            var compArr = new JsonArray();
            foreach (var c in deltaComponents)
                compArr.Add(c.DeepClone());
            messages.Add(new JsonObject
            {
                ["version"] = ctx.Version,
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = scope.SurfaceId,
                    ["components"] = compArr
                }
            });
        }
        messages.AddRange(dataUpdates);
        if (messages.Count > 0)
            HasEmitted = true;
        return messages;
    }

    private DepSnap MakeDepSnapshot(SurfaceScope scope, string dep, CompileContext ctx)
    {
        scope.RawSymbols.TryGetValue(dep, out var depAst);
        if (depAst is CallNode call)
        {
            var catId = call.Kwargs.GetValueOrDefault("catalogId") as string;
            if (_compiler.DefinesComponent(call.Name, catId))
                return new DepSnap(depAst, ExpressCompiler.ResolveComponentId(dep, call, ctx.AtLeastV10));
        }
        return new DepSnap(depAst, null);
    }

    private JsonObject? EarlierScopeComponent(ScopeStreamState currentState, string surfaceId, string compId)
    {
        JsonObject? found = null;
        foreach (var st in _scopeStates.Values)
        {
            if (ReferenceEquals(st, currentState))
                break;
            if (st.SurfaceId == surfaceId && st.EmittedComponents.TryGetValue(compId, out var comp))
                found = (JsonObject)comp.DeepClone();
        }
        return found;
    }

    private (List<JsonObject> Compiled, bool HasPending) CollectReadyComponents(
        SurfaceScope scope,
        ScopeStreamState state,
        CompileContext ctx)
    {
        _compiler.SeedScopeComponentIds(scope, ctx);
        var compiled = new List<JsonObject>();
        bool hasPending = false;
        var superseded = new List<string>();

        foreach (var (varName, ast) in scope.RawSymbols)
        {
            List<JsonObject> varComps;
            if (state.CompiledCache.TryGetValue(varName, out var cached) &&
                ReferenceEquals(cached.Ast, ast) &&
                (cached.InlineDelta == 0 || cached.PrevInline == ctx.InlineCounter) &&
                cached.NewGeneratedIds.All(gid => !ctx.UsedIds.Contains(gid)) &&
                cached.Deps.All(kv => MakeDepSnapshot(scope, kv.Key, ctx).Equals(kv.Value)))
            {
                varComps = cached.Comps;
                ctx.InlineCounter += cached.InlineDelta;
                foreach (var gid in cached.NewGeneratedIds)
                    ctx.UsedIds.Add(gid);
            }
            else
            {
                int prevInline = ctx.InlineCounter;
                var prevUsedIds = new HashSet<string>(ctx.UsedIds, StringComparer.Ordinal);
                ctx.ReferencedVars.Clear();
                JsonObject? compDict;
                try
                {
                    compDict = _compiler.CompileAstNode(varName, ast, scope.RawSymbols, ctx);
                }
                catch (PendingVariableException)
                {
                    ctx.ExtraComponents = [];
                    ctx.InlineCounter = prevInline;
                    ctx.UsedIds = prevUsedIds;
                    hasPending = true;
                    continue;
                }
                varComps = compDict is not null ? [compDict, .. ctx.ExtraComponents] : [];
                ctx.ExtraComponents = [];
                var deps = ctx.ReferencedVars.ToDictionary(
                    dep => dep,
                    dep => MakeDepSnapshot(scope, dep, ctx),
                    StringComparer.Ordinal);
                var newGenIds = ctx.UsedIds.Where(gid => !prevUsedIds.Contains(gid)).ToList();
                state.CompiledCache[varName] = new CompiledVarCacheEntry(
                    ast,
                    varComps,
                    deps,
                    prevInline,
                    ctx.InlineCounter - prevInline,
                    newGenIds);
            }

            if (varComps.Count > 0)
            {
                var newId = varComps[0]["id"]!.GetValue<string>();
                if (state.VarIds.TryGetValue(varName, out var oldId) && oldId != newId)
                    superseded.Add(oldId);
                state.VarIds[varName] = newId;
                compiled.AddRange(varComps);
            }
        }

        if (superseded.Count > 0)
        {
            var activeIds = compiled.Select(c => c["id"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
            foreach (var oldId in superseded)
            {
                if (!activeIds.Contains(oldId))
                {
                    state.EmittedComponents.Remove(oldId);
                    var earlier = EarlierScopeComponent(state, scope.SurfaceId, oldId);
                    if (earlier is not null)
                        compiled.Add(earlier);
                    else
                        SupersededComponents.Add((scope.SurfaceId, oldId));
                }
            }
        }

        return (compiled, hasPending);
    }

    private Dictionary<string, JsonNode?> CollectReadyData(
        SurfaceScope scope,
        ScopeStreamState state,
        CompileContext ctx)
    {
        var compiled = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var (pathName, astVal) in scope.DataPathAssignments)
        {
            if (state.DataCache.TryGetValue(pathName, out var cached) &&
                ReferenceEquals(cached.Ast, astVal) &&
                cached.Deps.All(kv => MakeDepSnapshot(scope, kv.Key, ctx).Equals(kv.Value)))
            {
                compiled[pathName] = cached.Value;
                continue;
            }

            ctx.ReferencedVars.Clear();
            JsonNode? val;
            try
            {
                val = _compiler.CompileDataValue(scope, astVal, ctx);
            }
            catch (PendingVariableException)
            {
                continue;
            }

            var deps = ctx.ReferencedVars.ToDictionary(
                dep => dep,
                dep => MakeDepSnapshot(scope, dep, ctx),
                StringComparer.Ordinal);
            state.DataCache[pathName] = new CompiledDataCacheEntry(astVal, val, deps);
            compiled[pathName] = val;
        }
        return compiled;
    }

    private static List<JsonObject> BuildDataUpdates(
        SurfaceScope scope,
        ScopeStreamState state,
        Dictionary<string, JsonNode?> compiledData,
        CompileContext ctx)
    {
        var updates = new List<JsonObject>();
        foreach (var (pathName, val) in compiledData)
        {
            if (state.EmittedDataPaths.TryGetValue(pathName, out var prevVal) &&
                JsonValuesEqualWithType(prevVal, val))
            {
                continue;
            }

            var pointer = ExpressCompiler.ToJsonPointer(pathName);
            if (pointer == "/" && val is not JsonObject)
            {
                throw new ExpressValidationError(
                    $"Cannot assign a non-map value to the root data path '$/' (got {val?.GetType().Name ?? "null"}).");
            }
            state.EmittedDataPaths[pathName] = val?.DeepClone();
            updates.Add(new JsonObject
            {
                ["version"] = ctx.Version,
                ["updateDataModel"] = new JsonObject
                {
                    ["surfaceId"] = scope.SurfaceId,
                    ["path"] = pointer,
                    ["value"] = val?.DeepClone()
                }
            });
        }
        return updates;
    }

    private static bool JsonValuesEqualWithType(JsonNode? a, JsonNode? b)
    {
        if (a is null || b is null)
            return a is null && b is null;
        return JsonNode.DeepEquals(a, b) && a.GetType() == b.GetType();
    }
}

public sealed record ExpressStreamSessionSnapshot
{
    internal ExpressStreamSessionSnapshot(
        Dictionary<int, ScopeStreamState> scopeStates,
        HashSet<int> emittedUnits,
        bool hasEmitted,
        string cachedPrefixText,
        List<StatementNode> cachedPrefixStatements,
        List<(string SurfaceId, string ComponentId)> supersededComponents)
    {
        ScopeStates = scopeStates;
        EmittedUnits = emittedUnits;
        HasEmitted = hasEmitted;
        CachedPrefixText = cachedPrefixText;
        CachedPrefixStatements = cachedPrefixStatements;
        SupersededComponents = supersededComponents;
    }

    internal Dictionary<int, ScopeStreamState> ScopeStates { get; }
    internal HashSet<int> EmittedUnits { get; }
    internal bool HasEmitted { get; }
    internal string CachedPrefixText { get; }
    internal List<StatementNode> CachedPrefixStatements { get; }
    internal List<(string SurfaceId, string ComponentId)> SupersededComponents { get; }
}

