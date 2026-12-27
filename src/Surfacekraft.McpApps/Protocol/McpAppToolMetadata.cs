using ModelContextProtocol.Extensions.Apps;

namespace Surfacekraft.McpApps;

/// <summary>
/// Normalized MCP Apps UI metadata extracted from an MCP tool's <c>_meta</c> object
/// (supporting both modern nested <c>_meta.ui.resourceUri</c> and legacy flat <c>_meta["ui/resourceUri"]</c>).
/// </summary>
/// <param name="ResourceUri">The validated <c>ui://</c> resource URI bound to the tool.</param>
/// <param name="Visibility">Principals allowed to invoke the tool (defaults to both model and app when empty).</param>
/// <param name="IsLegacyFormat"><see langword="true"/> when resolved from legacy flat <c>_meta["ui/resourceUri"]</c>.</param>
public sealed record McpAppToolMetadata(
    string ResourceUri,
    IReadOnlyList<string> Visibility,
    bool IsLegacyFormat = false)
{
    /// <summary>Gets a value indicating whether the tool is visible to the LLM model.</summary>
    public bool IsVisibleToModel =>
        Visibility.Count == 0 ||
        Visibility.Any(v => string.Equals(v, McpUiToolVisibility.Model, StringComparison.OrdinalIgnoreCase));

    /// <summary>Gets a value indicating whether the tool is visible to the guest MCP App iframe.</summary>
    public bool IsVisibleToApp =>
        Visibility.Count == 0 ||
        Visibility.Any(v => string.Equals(v, McpUiToolVisibility.App, StringComparison.OrdinalIgnoreCase));
}
