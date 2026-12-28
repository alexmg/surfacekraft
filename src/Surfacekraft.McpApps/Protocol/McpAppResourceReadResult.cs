namespace Surfacekraft.McpApps;

/// <summary>
/// Raw MCP <c>resources/read</c> payload supporting both text (<see cref="Text"/>) and binary
/// (<see cref="BlobBase64"/>) resources with arbitrary MIME types.
/// </summary>
/// <param name="Uri">The canonical resource URI.</param>
/// <param name="MimeType">Optional MIME type reported by the MCP server.</param>
/// <param name="Text">UTF-8 text resource payload when the resource is textual.</param>
/// <param name="BlobBase64">Base64-encoded binary resource payload when the resource is binary.</param>
public sealed record McpAppResourceReadResult(
    string Uri,
    string? MimeType,
    string? Text = null,
    string? BlobBase64 = null)
{
    /// <summary>Gets a value indicating whether this resource carries binary base64 data.</summary>
    public bool IsBlob => BlobBase64 is not null;
}
