namespace Surfacekraft.McpApps;

/// <summary>
/// Fetched and validated <c>ui://</c> HTML resource snapshot ready to serve to an MCP App iframe.
/// </summary>
/// <param name="ResourceUri">The <c>ui://</c> URI that was read.</param>
/// <param name="Html">The HTML bundle text.</param>
/// <param name="MimeType">Resource MIME type (typically <c>text/html;profile=mcp-app</c>).</param>
/// <param name="Metadata">Parsed resource UI metadata (<c>_meta.ui</c>).</param>
/// <param name="Csp">Compiled strict CSP and sanitized iframe permissions.</param>
public sealed record McpAppResourceSnapshot(
    string ResourceUri,
    string Html,
    string MimeType,
    McpAppResourceMetadata Metadata,
    McpAppCspBuildResult Csp);
