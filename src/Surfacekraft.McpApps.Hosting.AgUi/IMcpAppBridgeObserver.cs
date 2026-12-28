namespace Surfacekraft.McpApps.Hosting.AgUi;

/// <summary>
/// Optional observer receiving audit and telemetry callbacks for MCP App host bridge events
/// (resource loads, policy decisions, and guest-initiated tool/resource calls).
/// </summary>
public interface IMcpAppBridgeObserver
{
    /// <summary>Called when an MCP App <c>ui://</c> resource is launched for a tool invocation.</summary>
    void OnAppLaunched(McpAppInvocationRecord record) { }

    /// <summary>Called when <see cref="McpAppBridgePolicy"/> evaluates a mediated guest RPC request.</summary>
    void OnBridgeDecision(
        string appId,
        string method,
        string serverId,
        string? toolOrResource,
        string decision,
        string? reason = null) { }

    /// <summary>Called after a guest-initiated <c>tools/call</c> completes on the backend MCP server.</summary>
    void OnToolCallExecuted(
        string appId,
        string serverId,
        string toolName,
        bool isError,
        TimeSpan elapsed) { }
}
