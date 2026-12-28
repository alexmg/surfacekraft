namespace Surfacekraft.Abstractions;

/// <summary>
/// Thread-safe in-memory map with a hard entry cap and per-entry absolute expiry, shared by the
/// Surfacekraft confirmation-token, resource-cache, and invocation-registry stores.
/// </summary>
/// <remarks>
/// Every mutation first drops expired entries, then evicts the oldest-inserted entries until the map is back
/// under <c>maxEntries</c>. Removed keys are gone immediately, so memory is bounded by <c>maxEntries</c> regardless
/// of how entries leave the map (consumption, invalidation, expiry, or eviction). Overwriting a key refreshes
/// its insertion order.
/// </remarks>
/// <typeparam name="TKey">The key type.</typeparam>
/// <typeparam name="TValue">The value type.</typeparam>
public sealed class BoundedExpiringMap<TKey, TValue>
    where TKey : notnull
{
    private readonly Lock _gate = new();
    private readonly Dictionary<TKey, Entry> _entries;
    private readonly int _maxEntries;
    private readonly TimeProvider _timeProvider;
    private long _sequence;

    /// <summary>Initializes a new <see cref="BoundedExpiringMap{TKey, TValue}"/>.</summary>
    /// <param name="maxEntries">The hard cap on retained entries; must be positive.</param>
    /// <param name="timeProvider">Optional clock used for expiry; defaults to <see cref="TimeProvider.System"/>.</param>
    /// <param name="comparer">Optional key comparer.</param>
    public BoundedExpiringMap(
        int maxEntries,
        TimeProvider? timeProvider = null,
        IEqualityComparer<TKey>? comparer = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxEntries, 0);

        _maxEntries = maxEntries;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _entries = new Dictionary<TKey, Entry>(comparer);
    }

    /// <summary>Gets the current number of retained entries (including entries that expired but were not yet pruned).</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>Adds or replaces <paramref name="key"/>, pruning expired entries and evicting the oldest entries over the cap.</summary>
    public void Set(TKey key, TValue value, DateTimeOffset expiresAt)
    {
        lock (_gate)
        {
            _entries.Remove(key);
            _entries[key] = new Entry(value, expiresAt, ++_sequence);
            PruneLocked();
        }
    }

    /// <summary>
    /// Reads <paramref name="key"/> without removing it, even when it is expired, so callers can report an
    /// expired state; returns <see langword="false"/> when the key is absent.
    /// </summary>
    public bool TryPeek(TKey key, out TValue value, out DateTimeOffset expiresAt)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var entry))
            {
                value = entry.Value;
                expiresAt = entry.ExpiresAt;
                return true;
            }
        }

        value = default!;
        expiresAt = default;
        return false;
    }

    /// <summary>Reads <paramref name="key"/>, removing it and returning <see langword="false"/> when it has expired.</summary>
    public bool TryGet(TKey key, out TValue value)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var entry))
            {
                if (entry.ExpiresAt > _timeProvider.GetUtcNow())
                {
                    value = entry.Value;
                    return true;
                }

                _entries.Remove(key);
            }
        }

        value = default!;
        return false;
    }

    /// <summary>Moves the expiry of an existing, non-removed <paramref name="key"/> (for sliding expiration).</summary>
    public void Touch(TKey key, DateTimeOffset expiresAt)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var entry))
            {
                _entries[key] = entry with { ExpiresAt = expiresAt };
            }
        }
    }

    /// <summary>Atomically removes <paramref name="key"/>, returning <see langword="true"/> only to the single caller that removed it.</summary>
    public bool TryRemove(TKey key)
    {
        lock (_gate)
        {
            return _entries.Remove(key);
        }
    }

    /// <summary>Removes every entry matching <paramref name="predicate"/> and returns how many were removed.</summary>
    public int RemoveWhere(Func<TKey, TValue, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        lock (_gate)
        {
            var doomed = new List<TKey>();
            foreach (var (key, entry) in _entries)
            {
                if (predicate(key, entry.Value))
                {
                    doomed.Add(key);
                }
            }

            foreach (var key in doomed)
            {
                _entries.Remove(key);
            }

            return doomed.Count;
        }
    }

    private void PruneLocked()
    {
        if (_entries.Count <= _maxEntries)
        {
            return;
        }

        var now = _timeProvider.GetUtcNow();
        var expired = new List<TKey>();
        foreach (var (key, entry) in _entries)
        {
            if (entry.ExpiresAt <= now)
            {
                expired.Add(key);
            }
        }

        foreach (var key in expired)
        {
            _entries.Remove(key);
        }

        while (_entries.Count > _maxEntries)
        {
            var oldestKey = default(TKey);
            var oldestSequence = long.MaxValue;
            foreach (var (key, entry) in _entries)
            {
                if (entry.Sequence < oldestSequence)
                {
                    oldestSequence = entry.Sequence;
                    oldestKey = key;
                }
            }

            _entries.Remove(oldestKey!);
        }
    }

    private readonly record struct Entry(TValue Value, DateTimeOffset ExpiresAt, long Sequence);
}
