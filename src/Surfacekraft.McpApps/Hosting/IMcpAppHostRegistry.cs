namespace Surfacekraft.McpApps;

/// <summary>
/// Tracks active MCP App invocations keyed by <c>appId</c> so host bridge endpoints can verify
/// owning servers and serve lazy-loaded <c>ui://</c> HTML resources.
/// </summary>
public interface IMcpAppHostRegistry
{
    /// <summary>Registers or replaces an active MCP App invocation record.</summary>
    void Register(McpAppInvocationRecord record);

    /// <summary>Attempts to look up an active MCP App invocation by <paramref name="appId"/>.</summary>
    bool TryGet(string appId, out McpAppInvocationRecord? record);

    /// <summary>
    /// Attempts to look up an active MCP App invocation by <paramref name="appId"/> and verifies that
    /// its bound <see cref="McpAppInvocationRecord.SessionKey"/> (when set) matches <paramref name="expectedSessionKey"/>.
    /// </summary>
    bool TryGetForSession(
        string appId,
        string? expectedSessionKey,
        out McpAppInvocationRecord? record,
        out bool sessionMismatch)
    {
        sessionMismatch = false;
        if (!TryGet(appId, out var candidate) || candidate is null)
        {
            record = null;
            return false;
        }

        if (candidate.SessionKey is not null &&
            !string.Equals(candidate.SessionKey, expectedSessionKey, StringComparison.Ordinal))
        {
            record = null;
            sessionMismatch = true;
            return false;
        }

        record = candidate;
        return true;
    }
}
