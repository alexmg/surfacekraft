namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Lightweight descriptor advertising an available UI-backed MCP App tool to
/// <see cref="IPresentationRouter"/> without coupling <c>Surfacekraft.IntelligentUi</c> to MCP SDK packages.
/// </summary>
/// <param name="ToolName">Exposed MCP tool name.</param>
/// <param name="Description">Optional human-readable tool description.</param>
/// <param name="ServerName">Optional display name of the owning MCP server.</param>
public sealed record McpAppRoutingToolHint(
    string ToolName,
    string? Description = null,
    string? ServerName = null);
