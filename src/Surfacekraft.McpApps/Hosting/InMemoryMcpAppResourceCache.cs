using System.Collections.Concurrent;

namespace Surfacekraft.McpApps;

/// <summary>
/// Thread-safe, bounded, TTL-enforced in-memory <see cref="IMcpAppResourceCache"/>.
/// </summary>
public sealed class InMemoryMcpAppResourceCache : IMcpAppResourceCache
{
    private readonly int _maxEntries;
    private readonly TimeSpan _entryTtl;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<CacheKey, CacheEntry> _entries = new();
    private readonly ConcurrentQueue<CacheKey> _order = new();

    /// <summary>Initializes a new <see cref="InMemoryMcpAppResourceCache"/>.</summary>
    public InMemoryMcpAppResourceCache(
        int maxEntries = 256,
        TimeSpan? entryTtl = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxEntries, 0);
        var resolvedTtl = entryTtl ?? TimeSpan.FromMinutes(15);
        if (resolvedTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(entryTtl), "Resource cache TTL must be positive.");
        }

        _maxEntries = maxEntries;
        _entryTtl = resolvedTtl;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public bool TryGet(string serverId, string resourceUri, out McpAppResourceSnapshot? snapshot)
    {
        snapshot = null;
        if (string.IsNullOrWhiteSpace(serverId) || string.IsNullOrWhiteSpace(resourceUri))
        {
            return false;
        }

        var key = new CacheKey(serverId.Trim(), resourceUri.Trim());
        if (!_entries.TryGetValue(key, out var entry))
        {
            return false;
        }

        if (entry.ExpiresAt <= _timeProvider.GetUtcNow())
        {
            _entries.TryRemove(key, out _);
            return false;
        }

        snapshot = entry.Snapshot;
        return true;
    }

    /// <inheritdoc />
    public void Set(string serverId, string resourceUri, McpAppResourceSnapshot snapshot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serverId);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceUri);
        ArgumentNullException.ThrowIfNull(snapshot);

        var key = new CacheKey(serverId.Trim(), resourceUri.Trim());
        var entry = new CacheEntry(snapshot, _timeProvider.GetUtcNow() + _entryTtl);

        if (_entries.TryAdd(key, entry))
        {
            _order.Enqueue(key);
            while (_entries.Count > _maxEntries && _order.TryDequeue(out var oldest))
            {
                _entries.TryRemove(oldest, out _);
            }
        }
        else
        {
            _entries[key] = entry;
        }
    }

    /// <inheritdoc />
    public void Invalidate(string serverId, string resourceUri)
    {
        if (string.IsNullOrWhiteSpace(serverId) || string.IsNullOrWhiteSpace(resourceUri))
        {
            return;
        }

        _entries.TryRemove(new CacheKey(serverId.Trim(), resourceUri.Trim()), out _);
    }

    /// <inheritdoc />
    public void InvalidateServer(string serverId)
    {
        if (string.IsNullOrWhiteSpace(serverId))
        {
            return;
        }

        var trimmed = serverId.Trim();
        foreach (var key in _entries.Keys)
        {
            if (string.Equals(key.ServerId, trimmed, StringComparison.Ordinal))
            {
                _entries.TryRemove(key, out _);
            }
        }
    }

    private readonly record struct CacheKey(string ServerId, string ResourceUri);

    private sealed record CacheEntry(McpAppResourceSnapshot Snapshot, DateTimeOffset ExpiresAt);
}
