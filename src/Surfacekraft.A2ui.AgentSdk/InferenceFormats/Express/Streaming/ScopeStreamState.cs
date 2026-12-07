using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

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
