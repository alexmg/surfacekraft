
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Immutable rollback snapshot of an <see cref="ExpressStreamSession"/>'s incremental compilation state.
/// </summary>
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
