using Surfacekraft.Abstractions;

namespace Surfacekraft.McpApps;

/// <summary>
/// Thread-safe, bounded, sliding-TTL in-memory implementation of <see cref="IMcpAppHostRegistry"/>.
/// </summary>
public sealed class InMemoryMcpAppHostRegistry : IMcpAppHostRegistry
{
    private readonly TimeSpan _entryTtl;
    private readonly TimeProvider _timeProvider;
    private readonly BoundedExpiringMap<string, McpAppInvocationRecord> _records;

    /// <summary>
    /// Initializes a new <see cref="InMemoryMcpAppHostRegistry"/> with a maximum retained entry count
    /// and optional sliding TTL.
    /// </summary>
    public InMemoryMcpAppHostRegistry(
        int maxEntries = 512,
        TimeSpan? entryTtl = null,
        TimeProvider? timeProvider = null)
    {
        var resolvedTtl = entryTtl ?? TimeSpan.FromHours(2);
        if (resolvedTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(entryTtl), "Registry entry TTL must be positive.");
        }

        _entryTtl = resolvedTtl;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _records = new BoundedExpiringMap<string, McpAppInvocationRecord>(maxEntries, _timeProvider, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public void Register(McpAppInvocationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        _records.Set(record.AppId, record, _timeProvider.GetUtcNow() + _entryTtl);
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
        if (!_records.TryGet(key, out var found))
        {
            return false;
        }

        if (checkSession &&
            found.SessionKey is not null &&
            !string.Equals(found.SessionKey, expectedSessionKey, StringComparison.Ordinal))
        {
            sessionMismatch = true;
            return false;
        }

        // Refresh sliding TTL only on authorized lookup.
        _records.Touch(key, _timeProvider.GetUtcNow() + _entryTtl);
        record = found;
        return true;
    }
}
