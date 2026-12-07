using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>Immutable point-in-time snapshot of <see cref="RendererState"/> used for transactional rollback.</summary>
/// <param name="Surfaces">Snapshots of tracked surfaces keyed by surface ID.</param>
/// <param name="CheckedSurfaceIds">Surface IDs whose component topology has already been validated.</param>
/// <param name="AssumedSurfaces">Surface IDs implicitly assumed to exist during stateless payload validation.</param>
/// <param name="PendingMessages">Optional buffered messages keyed by surface ID.</param>
/// <param name="BaselineComponents">Optional baseline component state used for rolling back provisional streaming edits.</param>
public sealed record RendererStateSnapshot(
    IReadOnlyDictionary<string, SurfaceSnapshot> Surfaces,
    IReadOnlySet<string> CheckedSurfaceIds,
    IReadOnlySet<string> AssumedSurfaces,
    IReadOnlyDictionary<string, IReadOnlyList<JsonObject>>? PendingMessages = null,
    IReadOnlyDictionary<string, Dictionary<string, (int Position, ComponentModel Component)?>>? BaselineComponents = null)
{
    /// <summary>Initializes a snapshot from surface states and checked surface identifiers.</summary>
    public RendererStateSnapshot(
        IReadOnlyDictionary<string, SurfaceSnapshot> surfaces,
        IReadOnlySet<string> checkedSurfaceIds)
        : this(surfaces, checkedSurfaceIds, new HashSet<string>(StringComparer.Ordinal), null, null)
    {
    }
}
