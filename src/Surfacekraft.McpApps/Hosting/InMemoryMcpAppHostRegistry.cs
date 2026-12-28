using System.Collections.Concurrent;

namespace Surfacekraft.McpApps;

/// <summary>
/// Thread-safe, bounded, sliding-TTL in-memory implementation of <see cref="IMcpAppHostRegistry"/>.
/// </summary>
public sealed class InMemoryMcpAppHostRegistry : IMcpAppHostRegistry
{
    private readonly int _maxEntries;
    private readonly TimeSpan _entryTtl;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, StoredEntry> _records = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _order = new();

    /// <summary>
    /// Initializes a new <see cref="InMemoryMcpAppHostRegistry"/> with a maximum retained entry count
    /// and optional sliding TTL.
    /// </summary>
    public InMemoryMcpAppHostRegistry(
        int maxEntries = 512,
        TimeSpan? entryTtl = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxEntries, 0);
        var resolvedTtl = entryTtl ?? TimeSpan.FromHours(2);
        if (resolvedTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(entryTtl), "Registry entry TTL must be positive.");
        }

        _maxEntries = maxEntries;
        _entryTtl = resolvedTtl;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public void Register(McpAppInvocationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var now = _timeProvider.GetUtcNow();
        var entry = new StoredEntry(record, now + _entryTtl);

        if (_records.TryAdd(record.AppId, entry))
        {
            _order.Enqueue(record.AppId);
            while (_records.Count > _maxEntries && _order.TryDequeue(out var oldest))
            {
                _records.TryRemove(oldest, out _);
            }
        }
        else
        {
            _records[record.AppId] = entry;
        }
    }

    /// <inheritdoc />
    public bool TryGet(string appId, out McpAppInvocationRecord? record) =>
        TryGetForSession(appId, expectedSessionKey: null, out record, out _, checkSession: false);

    /// <inheritdoc />
    public bool TryGetForSession(
        string appId,
        string? expectedSessionKey,
        out McpAppInvocationRecord? record,
        out bool sessionMismatch) =>
        TryGetForSession(appId, expectedSessionKey, out record, out sessionMismatch, checkSession: true);

    private bool TryGetForSession(
        string appId,
        string? expectedSessionKey,
        out McpAppInvocationRecord? record,
        out bool sessionMismatch,
        bool checkSession)
    {
        record = null;
        sessionMismatch = false;
        if (string.IsNullOrWhiteSpace(appId))
        {
            return false;
        }

        var key = appId.Trim();
        if (!_records.TryGetValue(key, out var entry))
        {
            return false;
        }

        var now = _timeProvider.GetUtcNow();
        if (entry.ExpiresAt <= now)
        {
            _records.TryRemove(key, out _);
            return false;
        }

        if (checkSession &&
            entry.Record.SessionKey is not null &&
            !string.Equals(entry.Record.SessionKey, expectedSessionKey, StringComparison.Ordinal))
        {
            sessionMismatch = true;
            return false;
        }

        // Refresh sliding TTL only on authorized lookup.
        entry.ExpiresAt = now + _entryTtl;
        record = entry.Record;
        return true;
    }

    private sealed class StoredEntry(McpAppInvocationRecord record, DateTimeOffset expiresAt)
    {
        private long _expiresAtUtcTicks = expiresAt.UtcTicks;

        public McpAppInvocationRecord Record { get; } = record;

        public DateTimeOffset ExpiresAt
        {
            get => new(Volatile.Read(ref _expiresAtUtcTicks), TimeSpan.Zero);
            set => Volatile.Write(ref _expiresAtUtcTicks, value.UtcTicks);
        }
    }
}
