namespace Surfacekraft.McpApps;

/// <summary>
/// Validation outcome returned by <see cref="IMcpAppConfirmationTokenStore.TryConsume"/>.
/// </summary>
public enum McpAppConfirmationValidationStatus
{
    /// <summary>The confirmation token was valid, matched all bound parameters, and has been consumed.</summary>
    Valid = 0,

    /// <summary>No confirmation token was supplied for a confirmation-gated tool call.</summary>
    TokenRequired = 1,

    /// <summary>The confirmation token is unknown, already consumed, or bound to a different app/server/tool.</summary>
    InvalidToken = 2,

    /// <summary>The confirmation token has expired.</summary>
    TokenExpired = 3,

    /// <summary>The tool call arguments do not match the canonical arguments hash approved when the token was issued.</summary>
    ArgumentsMismatch = 4,

    /// <summary>The active session does not match the session that received the confirmation token.</summary>
    SessionMismatch = 5,
}
