using System.Security.Cryptography;
using Surfacekraft.Abstractions;

namespace Surfacekraft.McpApps;

/// <summary>
/// Thread-safe, bounded, TTL-enforced in-memory <see cref="IMcpAppConfirmationTokenStore"/>.
/// </summary>
public sealed class InMemoryMcpAppConfirmationTokenStore : IMcpAppConfirmationTokenStore
{
    private readonly TimeSpan _tokenTtl;
    private readonly TimeProvider _timeProvider;
    private readonly BoundedExpiringMap<string, TokenEntry> _entries;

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

        _tokenTtl = resolvedTtl;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _entries = new BoundedExpiringMap<string, TokenEntry>(maxEntries, _timeProvider, StringComparer.Ordinal);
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

        var entry = new TokenEntry(
            appId.Trim(),
            sessionKey,
            serverId.Trim(),
            toolName.Trim(),
            argumentsHash);

        _entries.Set(token, entry, _timeProvider.GetUtcNow() + _tokenTtl);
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
        if (!_entries.TryPeek(trimmedToken, out var entry, out var expiresAt))
        {
            return new McpAppConfirmationValidationResult(
                McpAppConfirmationValidationStatus.InvalidToken,
                "Confirmation token is invalid or has already been used.");
        }

        if (expiresAt <= _timeProvider.GetUtcNow())
        {
            _entries.TryRemove(trimmedToken);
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

        // Atomically consume the single-use token: only one concurrent caller removes it.
        if (!_entries.TryRemove(trimmedToken))
        {
            return new McpAppConfirmationValidationResult(
                McpAppConfirmationValidationStatus.InvalidToken,
                "Confirmation token has already been used.");
        }

        return McpAppConfirmationValidationResult.Success;
    }

    private sealed record TokenEntry(
        string AppId,
        string? SessionKey,
        string ServerId,
        string ToolName,
        string ArgumentsHash);
}
