namespace Surfacekraft.McpApps;

/// <summary>
/// Active rendered MCP App registration tracked by <see cref="IMcpAppHostRegistry"/>
/// to authorize guest-initiated bridge RPC calls and serve lazy HTML bundles.
/// </summary>
/// <param name="AppId">Unique invocation identifier (matches <c>mcp-app:{AppId}</c>).</param>
/// <param name="ServerId">Owning MCP server identifier.</param>
/// <param name="ServerName">Human-readable MCP server name.</param>
/// <param name="ToolName">MCP tool that launched the app.</param>
/// <param name="Resource">Fetched and validated <c>ui://</c> resource snapshot.</param>
/// <param name="CreatedAt">UTC timestamp when the app invocation was registered.</param>
/// <param name="SessionKey">Optional owning session/principal scope key bound to this invocation.</param>
public sealed record McpAppInvocationRecord(
    string AppId,
    string ServerId,
    string ServerName,
    string ToolName,
    McpAppResourceSnapshot Resource,
    DateTimeOffset CreatedAt,
    string? SessionKey = null);
