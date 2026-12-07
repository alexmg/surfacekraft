namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Deterministic allocator generating scoped component IDs for flattened A2UI subtrees
/// (matches upstream <c>a2ui.builder.core.id_allocator.IdAllocator</c>).
/// </summary>
public sealed class IdAllocator
{
    private readonly Dictionary<string, int> _counters = new(StringComparer.Ordinal);
    private readonly HashSet<string> _existingIds;

    /// <summary>Initializes a new <see cref="IdAllocator"/> with <paramref name="scopePrefix"/> and optional reserved <paramref name="existingIds"/>.</summary>
    public IdAllocator(string scopePrefix = "c", IEnumerable<string>? existingIds = null)
    {
        ScopePrefix = scopePrefix;
        _existingIds = existingIds is not null
            ? new HashSet<string>(existingIds, StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>The scope prefix prepended to allocated component IDs.</summary>
    public string ScopePrefix { get; }

    /// <summary>Allocates a deterministic, collision-free scoped ID for a component.</summary>
    public string Allocate(string componentName, string? preferredId = null)
    {
        if (!string.IsNullOrEmpty(preferredId))
        {
            var preferredCandidate = $"{ScopePrefix}__{preferredId}";
            _existingIds.Add(preferredCandidate);
            return preferredCandidate;
        }

        var prefix = componentName.ToLowerInvariant();
        while (true)
        {
            _counters.TryGetValue(prefix, out var count);
            count++;
            _counters[prefix] = count;
            var candidate = $"{ScopePrefix}__{prefix}_{count}";
            if (_existingIds.Add(candidate))
            {
                return candidate;
            }
        }
    }
}
