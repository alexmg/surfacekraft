using ModelContextProtocol.Extensions.Apps;

namespace Surfacekraft.McpApps;

/// <summary>
/// Normalized MCP Apps resource metadata extracted from a <c>ui://</c> resource's <c>_meta.ui</c> object.
/// </summary>
/// <param name="Csp">Declared Content Security Policy allowlists, if any.</param>
/// <param name="Permissions">Requested iframe sandbox permissions (for example, <c>"clipboard-write"</c>).</param>
/// <param name="Domain">Optional dedicated origin domain declared by the resource.</param>
/// <param name="PrefersBorder">Whether the resource prefers a visual border around the rendered frame.</param>
public sealed record McpAppResourceMetadata(
    McpUiResourceCsp? Csp = null,
    IReadOnlyList<string>? Permissions = null,
    string? Domain = null,
    bool PrefersBorder = true)
{
    /// <summary>Default resource metadata with no external CSP domains and no extra sandbox permissions.</summary>
    public static McpAppResourceMetadata Empty { get; } = new(null, [], null, true);
}
