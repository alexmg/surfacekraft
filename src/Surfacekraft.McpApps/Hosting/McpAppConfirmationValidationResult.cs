namespace Surfacekraft.McpApps;

/// <summary>
/// Result of validating and consuming a server-issued MCP App tool-confirmation token.
/// </summary>
/// <param name="Status">Structured validation outcome.</param>
/// <param name="ErrorMessage">Human-readable rejection detail when <see cref="IsValid"/> is <see langword="false"/>.</param>
public sealed record McpAppConfirmationValidationResult(
    McpAppConfirmationValidationStatus Status,
    string? ErrorMessage = null)
{
    /// <summary>Gets a shared successful validation result.</summary>
    public static McpAppConfirmationValidationResult Success { get; } =
        new(McpAppConfirmationValidationStatus.Valid);

    /// <summary>Gets a value indicating whether the confirmation token was accepted and consumed.</summary>
    public bool IsValid => Status == McpAppConfirmationValidationStatus.Valid;

    /// <summary>Gets the machine-readable wire error code corresponding to <see cref="Status"/>.</summary>
    public string Code => Status switch
    {
        McpAppConfirmationValidationStatus.Valid => "valid",
        McpAppConfirmationValidationStatus.TokenRequired => "token_required",
        McpAppConfirmationValidationStatus.InvalidToken => "invalid_token",
        McpAppConfirmationValidationStatus.TokenExpired => "token_expired",
        McpAppConfirmationValidationStatus.ArgumentsMismatch => "arguments_mismatch",
        McpAppConfirmationValidationStatus.SessionMismatch => "session_mismatch",
        _ => "invalid_token",
    };
}
