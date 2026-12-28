namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// Controls how <see cref="IntelligentUiAguiAgent"/> behaves if a UI-backed MCP App launches
/// during a turn routed to A2UI or Intelligent UI.
/// </summary>
public enum McpAppCollisionPolicy
{
    /// <summary>Allow both the MCP App surface and the secondary A2UI / Intelligent UI surface to stream.</summary>
    AllowBoth = 0,

    /// <summary>
    /// Once an <c>mcp-app</c> activity has been emitted during the turn, suppress subsequent secondary
    /// A2UI or Intelligent UI activity frames while keeping assistant text intact.
    /// </summary>
    SuppressSecondaryUi = 1,

    /// <summary>
    /// Prefer MCP Apps whenever the request routes through <c>auto</c> and a matching MCP App tool executes,
    /// suppressing secondary A2UI or Intelligent UI activity frames once an <c>mcp-app</c> launches.
    /// </summary>
    PreferMcpApp = 2,
}
