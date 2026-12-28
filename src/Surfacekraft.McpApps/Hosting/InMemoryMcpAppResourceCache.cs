using Surfacekraft.Abstractions;

namespace Surfacekraft.McpApps;

/// <summary>
/// Thread-safe, bounded, TTL-enforced in-memory <see cref="IMcpAppResourceCache"/>.
/// </summary>
public sealed class InMemoryMcpAppResourceCache : IMcpAppResourceCache
{
    private readonly TimeSpan _entryTtl;
    private readonly TimeProvider _timeProvider;
    private readonly BoundedExpiringMap<CacheKey, McpAppResourceSnapshot> _entries;

    /// <summary>Initializes a new <see cref="InMemoryMcpAppResourceCache"/>.</summary>
    public InMemoryMcpAppResourceCache(
        int maxEntries = 256,
        TimeSpan? entryTtl = null,
        TimeProvider? timeProvider = null)
    {
        var resolvedTtl = entryTtl ?? TimeSpan.FromMinutes(15);
        if (resolvedTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(entryTtl), "Resource cache TTL must be positive.");
        }

        _entryTtl = resolvedTtl;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _entries = new BoundedExpiringMap<CacheKey, McpAppResourceSnapshot>(maxEntries, _timeProvider);
    }

    /// <inheritdoc />
    public bool TryGet(string serverId, string resourceUri, out McpAppResourceSnapshot? snapshot)
    {
        snapshot = null;
        if (string.IsNullOrWhiteSpace(serverId) || string.IsNullOrWhiteSpace(resourceUri))
        {
            return false;
        }

        if (_entries.TryGet(new CacheKey(serverId.Trim(), resourceUri.Trim()), out var cached))
        {
            snapshot = cached;
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public void Set(string serverId, string resourceUri, McpAppResourceSnapshot snapshot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serverId);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceUri);
        ArgumentNullException.ThrowIfNull(snapshot);

        _entries.Set(
            new CacheKey(serverId.Trim(), resourceUri.Trim()),
            snapshot,
            _timeProvider.GetUtcNow() + _entryTtl);
    }

    /// <inheritdoc />
    public void Invalidate(string serverId, string resourceUri)
    {
        if (string.IsNullOrWhiteSpace(serverId) || string.IsNullOrWhiteSpace(resourceUri))
        {
            return;
        }

        _entries.TryRemove(new CacheKey(serverId.Trim(), resourceUri.Trim()));
    }

    /// <inheritdoc />
    public void InvalidateServer(string serverId)
    {
        if (string.IsNullOrWhiteSpace(serverId))
        {
            return;
        }

        var trimmed = serverId.Trim();
        _entries.RemoveWhere((key, _) => string.Equals(key.ServerId, trimmed, StringComparison.Ordinal));
    }

    private readonly record struct CacheKey(string ServerId, string ResourceUri);
}
