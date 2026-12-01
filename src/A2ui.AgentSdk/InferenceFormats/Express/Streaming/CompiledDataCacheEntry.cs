using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.InferenceFormats.Express;

internal sealed record CompiledDataCacheEntry(
    object? Ast,
    JsonNode? Value,
    Dictionary<string, DepSnap> Deps);
