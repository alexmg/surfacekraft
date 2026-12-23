namespace Surfacekraft.McpApps;

/// <summary>
/// Tool metadata returned by <see cref="IMcpAppHostBackend.FindToolAsync"/> so <see cref="McpAppBridgePolicy"/>
/// can evaluate read-only, destructive, and visibility constraints.
/// </summary>
/// <param name="ServerId">Owning MCP server identifier.</param>
/// <param name="ServerName">Human-readable MCP server name.</param>
/// <param name="ToolName">Raw MCP tool name on the server.</param>
/// <param name="ReadOnlyHint">Optional MCP <c>readOnlyHint</c> annotation.</param>
/// <param name="DestructiveHint">Optional MCP <c>destructiveHint</c> annotation.</param>
/// <param name="IsVisibleToApp">Whether MCP Apps visibility permits guest invocation.</param>
public sealed record McpAppToolDescriptor(
    string ServerId,
    string ServerName,
    string ToolName,
    bool? ReadOnlyHint = null,
    bool? DestructiveHint = null,
    bool IsVisibleToApp = true);
