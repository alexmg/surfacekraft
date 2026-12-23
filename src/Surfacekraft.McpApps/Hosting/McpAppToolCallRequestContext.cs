namespace Surfacekraft.McpApps;

/// <summary>
/// Context describing a guest MCP App iframe's request to invoke a server tool via <c>tools/call</c>.
/// </summary>
/// <param name="OwningServerId">Identifier of the MCP server that served the active MCP App.</param>
/// <param name="TargetServerId">Identifier of the MCP server being called.</param>
/// <param name="ToolName">Raw tool name requested by the guest iframe.</param>
/// <param name="ReadOnlyHint">Tool's MCP <c>readOnlyHint</c> annotation, if declared.</param>
/// <param name="DestructiveHint">Tool's MCP <c>destructiveHint</c> annotation, if declared.</param>
/// <param name="IsVisibleToApp">Whether the tool's MCP Apps visibility allows invocation from guest apps.</param>
/// <param name="UserConfirmed">Whether the host UI recorded explicit user confirmation for this call.</param>
public sealed record McpAppToolCallRequestContext(
    string OwningServerId,
    string TargetServerId,
    string ToolName,
    bool? ReadOnlyHint = null,
    bool? DestructiveHint = null,
    bool IsVisibleToApp = true,
    bool UserConfirmed = false);
