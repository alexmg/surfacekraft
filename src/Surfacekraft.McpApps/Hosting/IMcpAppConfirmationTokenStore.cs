namespace Surfacekraft.McpApps;

/// <summary>
/// Issues and consumes short-lived, single-use server confirmation tokens binding a user's
/// approval of a confirmation-gated MCP App <c>tools/call</c> to the exact app, session, server,
/// tool, and canonical arguments hash.
/// </summary>
public interface IMcpAppConfirmationTokenStore
{
    /// <summary>Issues a new single-use confirmation challenge token for the specified invocation parameters.</summary>
    string Issue(
        string appId,
        string? sessionKey,
        string serverId,
        string toolName,
        string argumentsHash);

    /// <summary>
    /// Validates and atomically consumes <paramref name="token"/> when it matches all bound parameters
    /// and has not expired.
    /// </summary>
    McpAppConfirmationValidationResult TryConsume(
        string? token,
        string appId,
        string? sessionKey,
        string serverId,
        string toolName,
        string argumentsHash);
}
