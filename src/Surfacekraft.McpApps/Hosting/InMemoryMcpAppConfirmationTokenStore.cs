using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Surfacekraft.McpApps;

/// <summary>
/// Thread-safe, bounded, TTL-enforced in-memory <see cref="IMcpAppConfirmationTokenStore"/>.
/// </summary>
public sealed class InMemoryMcpAppConfirmationTokenStore : IMcpAppConfirmationTokenStore
{
    private readonly TimeSpan _tokenTtl;
    private readonly int _maxEntries;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, TokenEntry> _entries = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _order = new();

    /// <summary>Initializes a new <see cref="InMemoryMcpAppConfirmationTokenStore"/>.</summary>
    public InMemoryMcpAppConfirmationTokenStore(
        TimeSpan? tokenTtl = null,
        int maxEntries = 2048,
        TimeProvider? timeProvider = null)
    {
        var resolvedTtl = tokenTtl ?? TimeSpan.FromMinutes(5);
        if (resolvedTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(tokenTtl), "Confirmation token TTL must be positive.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxEntries, 0);

        _tokenTtl = resolvedTtl;
        _maxEntries = maxEntries;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string Issue(
        string appId,
        string? sessionKey,
        string serverId,
        string toolName,
        string argumentsHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        ArgumentException.ThrowIfNullOrWhiteSpace(serverId);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);
        ArgumentException.ThrowIfNullOrWhiteSpace(argumentsHash);

        var bytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var now = _timeProvider.GetUtcNow();
        var entry = new TokenEntry(
            appId.Trim(),
            sessionKey,
            serverId.Trim(),
            toolName.Trim(),
            argumentsHash,
            now + _tokenTtl);

        _entries[token] = entry;
        _order.Enqueue(token);
        PruneExpiredAndOverflow(now);

        return token;
    }

    /// <inheritdoc />
    public McpAppConfirmationValidationResult TryConsume(
        string? token,
        string appId,
        string? sessionKey,
        string serverId,
        string toolName,
        string argumentsHash)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return new McpAppConfirmationValidationResult(
                McpAppConfirmationValidationStatus.TokenRequired,
                "A server-issued confirmationToken is required to approve this tool call.");
        }

        var trimmedToken = token.Trim();
        if (!_entries.TryGetValue(trimmedToken, out var entry))
        {
            return new McpAppConfirmationValidationResult(
                McpAppConfirmationValidationStatus.InvalidToken,
                "Confirmation token is invalid or has already been used.");
        }

        var now = _timeProvider.GetUtcNow();
        if (entry.ExpiresAt <= now)
        {
            _entries.TryRemove(trimmedToken, out _);
            return new McpAppConfirmationValidationResult(
                McpAppConfirmationValidationStatus.TokenExpired,
                "Confirmation token has expired. Please re-submit the tool call to request a fresh approval.");
        }

        if (!string.Equals(entry.SessionKey, sessionKey, StringComparison.Ordinal))
        {
            return new McpAppConfirmationValidationResult(
                McpAppConfirmationValidationStatus.SessionMismatch,
                "Confirmation token does not belong to the active session.");
        }

        if (!string.Equals(entry.AppId, appId?.Trim(), StringComparison.Ordinal) ||
            !string.Equals(entry.ServerId, serverId?.Trim(), StringComparison.Ordinal) ||
            !string.Equals(entry.ToolName, toolName?.Trim(), StringComparison.Ordinal))
        {
            return new McpAppConfirmationValidationResult(
                McpAppConfirmationValidationStatus.InvalidToken,
                "Confirmation token does not match the requested app, server, or tool.");
        }

        if (!string.Equals(entry.ArgumentsHash, argumentsHash, StringComparison.Ordinal))
        {
            return new McpAppConfirmationValidationResult(
                McpAppConfirmationValidationStatus.ArgumentsMismatch,
                "Tool call arguments were modified after confirmation was requested.");
        }

        // Atomically consume single-use token.
        if (!_entries.TryRemove(trimmedToken, out _))
        {
            return new McpAppConfirmationValidationResult(
                McpAppConfirmationValidationStatus.InvalidToken,
                "Confirmation token has already been used.");
        }

        return McpAppConfirmationValidationResult.Success;
    }

    private void PruneExpiredAndOverflow(DateTimeOffset now)
    {
        while (_entries.Count > _maxEntries && _order.TryDequeue(out var oldest))
        {
            _entries.TryRemove(oldest, out _);
        }

        // Opportunistically drop expired entries from the head of the queue.
        while (_order.TryPeek(out var head) &&
               _entries.TryGetValue(head, out var entry) &&
               entry.ExpiresAt <= now)
        {
            if (_order.TryDequeue(out var expired))
            {
                _entries.TryRemove(expired, out _);
            }
        }
    }

    private sealed record TokenEntry(
        string AppId,
        string? SessionKey,
        string ServerId,
        string ToolName,
        string ArgumentsHash,
        DateTimeOffset ExpiresAt);
}
