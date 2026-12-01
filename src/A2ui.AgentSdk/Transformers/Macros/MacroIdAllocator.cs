
namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>Deterministic allocator generating scoped component IDs matching upstream <c>IdAllocator</c>.</summary>
public sealed class MacroIdAllocator
{
    private readonly string _scopePrefix;
    private readonly Dictionary<string, int> _counters = new(StringComparer.Ordinal);
    private readonly HashSet<string> _existingIds;

    public MacroIdAllocator(string scopePrefix = "c", IEnumerable<string>? existingIds = null)
    {
        _scopePrefix = scopePrefix;
        _existingIds = existingIds is not null
            ? new HashSet<string>(existingIds, StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
    }

    public string Allocate(string componentName, string? preferredId = null)
    {
        if (!string.IsNullOrEmpty(preferredId))
        {
            var preferredCandidate = $"{_scopePrefix}__{preferredId}";
            _existingIds.Add(preferredCandidate);
            return preferredCandidate;
        }

        var prefix = componentName.ToLowerInvariant();
        while (true)
        {
            _counters.TryGetValue(prefix, out var count);
            count++;
            _counters[prefix] = count;
            var candidate = $"{_scopePrefix}__{prefix}_{count}";
            if (_existingIds.Add(candidate))
            {
                return candidate;
            }
        }
    }
}
