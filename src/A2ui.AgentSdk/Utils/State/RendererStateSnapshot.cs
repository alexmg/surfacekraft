using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Utils;

public sealed record RendererStateSnapshot(
    IReadOnlyDictionary<string, SurfaceSnapshot> Surfaces,
    IReadOnlySet<string> CheckedSurfaceIds,
    IReadOnlySet<string> AssumedSurfaces,
    IReadOnlyDictionary<string, IReadOnlyList<JsonObject>>? PendingMessages = null,
    IReadOnlyDictionary<string, Dictionary<string, (int Position, ComponentModel Component)?>>? BaselineComponents = null)
{
    public RendererStateSnapshot(
        IReadOnlyDictionary<string, SurfaceSnapshot> surfaces,
        IReadOnlySet<string> checkedSurfaceIds)
        : this(surfaces, checkedSurfaceIds, new HashSet<string>(StringComparer.Ordinal), null, null)
    {
    }
}
