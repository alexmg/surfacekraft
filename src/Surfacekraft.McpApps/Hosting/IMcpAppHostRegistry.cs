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
}
