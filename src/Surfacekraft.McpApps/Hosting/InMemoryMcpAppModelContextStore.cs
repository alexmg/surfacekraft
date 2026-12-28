using System.Collections.Concurrent;
using System.Text;

namespace Surfacekraft.McpApps;

/// <summary>
/// Thread-safe, bounded, TTL-enforced in-memory <see cref="IMcpAppModelContextStore"/>.
/// </summary>
public sealed class InMemoryMcpAppModelContextStore : IMcpAppModelContextStore
{
    private readonly int _maxCharsPerApp;
    private readonly TimeSpan _entryTtl;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, StoredContext>> _byScope =
        new(StringComparer.Ordinal);

    /// <summary>Initializes a new <see cref="InMemoryMcpAppModelContextStore"/>.</summary>
    public InMemoryMcpAppModelContextStore(
        int maxCharsPerApp = 4_000,
        TimeSpan? entryTtl = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxCharsPerApp, 0);
        var resolvedTtl = entryTtl ?? TimeSpan.FromHours(2);
        if (resolvedTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(entryTtl), "Model context TTL must be positive.");
        }

        _maxCharsPerApp = maxCharsPerApp;
        _entryTtl = resolvedTtl;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public void Upsert(string scopeKey, McpAppModelContextEntry entry)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeKey);
        ArgumentNullException.ThrowIfNull(entry);

        var trimmedText = (entry.ContextText ?? string.Empty).Trim();
        if (trimmedText.Length > _maxCharsPerApp)
        {
            trimmedText = trimmedText[.._maxCharsPerApp];
        }

        var normalized = entry with
        {
            ContextText = trimmedText,
            UpdatedAt = _timeProvider.GetUtcNow(),
        };

        var scopeMap = _byScope.GetOrAdd(scopeKey.Trim(), static _ => new ConcurrentDictionary<string, StoredContext>(StringComparer.Ordinal));
        if (string.IsNullOrEmpty(trimmedText))
        {
            scopeMap.TryRemove(entry.AppId, out _);
            return;
        }

        scopeMap[entry.AppId] = new StoredContext(normalized, _timeProvider.GetUtcNow() + _entryTtl);
    }

    /// <inheritdoc />
    public IReadOnlyList<McpAppModelContextEntry> GetEntries(string scopeKey)
    {
        if (string.IsNullOrWhiteSpace(scopeKey) ||
            !_byScope.TryGetValue(scopeKey.Trim(), out var scopeMap))
        {
            return [];
        }

        var now = _timeProvider.GetUtcNow();
        var results = new List<McpAppModelContextEntry>();
        foreach (var (appId, stored) in scopeMap)
        {
            if (stored.ExpiresAt <= now)
            {
                scopeMap.TryRemove(appId, out _);
                continue;
            }

            results.Add(stored.Entry);
        }

        results.Sort(static (a, b) => a.UpdatedAt.CompareTo(b.UpdatedAt));
        return results;
    }

    /// <inheritdoc />
    public string? FormatPromptContext(string scopeKey)
    {
        var entries = GetEntries(scopeKey);
        if (entries.Count == 0)
        {
            return null;
        }

        var sb = new StringBuilder();
        sb.AppendLine("Active MCP App UI state updated by the user:");
        foreach (var entry in entries)
        {
            sb.Append("- [").Append(entry.ServerId).Append(':').Append(entry.ToolName).Append("] ");
            sb.AppendLine(entry.ContextText);
        }

        return sb.ToString().TrimEnd();
    }

    private sealed record StoredContext(McpAppModelContextEntry Entry, DateTimeOffset ExpiresAt);
}
