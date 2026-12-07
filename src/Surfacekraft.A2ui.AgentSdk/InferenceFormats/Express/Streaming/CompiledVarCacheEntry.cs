using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

internal sealed record CompiledVarCacheEntry(
    object? Ast,
    List<JsonObject> Comps,
    Dictionary<string, DepSnap> Deps,
    int PrevInline,
    int InlineDelta,
    List<string> NewGeneratedIds);
