using System.Collections.Concurrent;

namespace Surfacekraft.McpApps;

/// <summary>
/// Thread-safe bounded in-memory implementation of <see cref="IMcpAppHostRegistry"/>.
/// </summary>
public sealed class InMemoryMcpAppHostRegistry : IMcpAppHostRegistry
{
    private readonly int _maxEntries;
    private readonly ConcurrentDictionary<string, McpAppInvocationRecord> _records = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _order = new();

    /// <summary>Initializes a new <see cref="InMemoryMcpAppHostRegistry"/> with a maximum retained entry count.</summary>
    public InMemoryMcpAppHostRegistry(int maxEntries = 512)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxEntries, 0);
        _maxEntries = maxEntries;
    }

    /// <inheritdoc />
    public void Register(McpAppInvocationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (_records.TryAdd(record.AppId, record))
        {
            _order.Enqueue(record.AppId);
            while (_records.Count > _maxEntries && _order.TryDequeue(out var oldest))
            {
                _records.TryRemove(oldest, out _);
            }
        }
        else
        {
            _records[record.AppId] = record;
        }
    }

    /// <inheritdoc />
    public bool TryGet(string appId, out McpAppInvocationRecord? record)
    {
        record = null;
        if (string.IsNullOrWhiteSpace(appId))
        {
            return false;
        }

        return _records.TryGetValue(appId.Trim(), out record);
    }
}
