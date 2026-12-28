namespace Surfacekraft.McpApps;

/// <summary>
/// Bounded model context update submitted by a mounted guest MCP App via SEP-1865
/// <c>ui/update-model-context</c> so subsequent LLM turns see user interactions inside the app.
/// </summary>
/// <param name="AppId">MCP App invocation identifier.</param>
/// <param name="ServerId">Owning MCP server identifier.</param>
/// <param name="ToolName">MCP tool that launched the app.</param>
/// <param name="ContextText">Bounded plain-text summary supplied by the app.</param>
/// <param name="UpdatedAt">UTC timestamp of the latest update.</param>
public sealed record McpAppModelContextEntry(
    string AppId,
    string ServerId,
    string ToolName,
    string ContextText,
    DateTimeOffset UpdatedAt);
