namespace Surfacekraft.McpApps;

/// <summary>
/// Helpers for filtering MCP tools according to SEP-1865 <c>_meta.ui.visibility</c> rules
/// (<c>"model"</c> vs. <c>"app"</c>).
/// </summary>
public static class McpAppToolFilter
{
    /// <summary>
    /// Returns <see langword="true"/> when a tool with <paramref name="metadata"/> may be exposed to the LLM model.
    /// Tools without UI metadata or with empty visibility default to model-visible.
    /// </summary>
    public static bool IsVisibleToModel(McpAppToolMetadata? metadata) =>
        metadata is null || metadata.IsVisibleToModel;

    /// <summary>
    /// Returns <see langword="true"/> when a tool with <paramref name="metadata"/> may be invoked by a guest MCP App iframe.
    /// Tools without UI metadata or with empty visibility default to app-visible.
    /// </summary>
    public static bool IsVisibleToApp(McpAppToolMetadata? metadata) =>
        metadata is null || metadata.IsVisibleToApp;

    /// <summary>
    /// Filters <paramref name="tools"/> to those permitted for LLM model visibility
    /// (excluding app-only tools declared with <c>visibility: ["app"]</c>).
    /// </summary>
    public static IEnumerable<T> FilterForModel<T>(
        IEnumerable<T> tools,
        Func<T, McpAppToolMetadata?> metadataSelector)
    {
        ArgumentNullException.ThrowIfNull(tools);
        ArgumentNullException.ThrowIfNull(metadataSelector);

        foreach (var tool in tools)
        {
            if (IsVisibleToModel(metadataSelector(tool)))
            {
                yield return tool;
            }
        }
    }
}
