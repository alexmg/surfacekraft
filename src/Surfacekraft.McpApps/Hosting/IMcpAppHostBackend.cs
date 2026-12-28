using System.Text.Json.Nodes;

namespace Surfacekraft.McpApps;

/// <summary>
/// Host abstraction connecting <see cref="McpAppEndpointExtensions"/> and <see cref="McpAppToolWrapper"/>
/// to connected MCP servers for mediated <c>tools/call</c> and <c>resources/read</c> execution.
/// </summary>
public interface IMcpAppHostBackend
{
    /// <summary>Looks up a tool descriptor on <paramref name="serverId"/> by raw <paramref name="toolName"/>.</summary>
    Task<McpAppToolDescriptor?> FindToolAsync(
        string serverId,
        string toolName,
        CancellationToken cancellationToken = default);

    /// <summary>Executes a tool call on <paramref name="serverId"/> with optional JSON <paramref name="arguments"/>.</summary>
    Task<McpAppToolExecutionResult> CallToolAsync(
        string serverId,
        string toolName,
        JsonObject? arguments,
        CancellationToken cancellationToken = default);

    /// <summary>Reads a <c>ui://</c> HTML app resource snapshot from <paramref name="serverId"/>.</summary>
    Task<McpAppResourceSnapshot?> ReadResourceAsync(
        string serverId,
        string resourceUri,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads an arbitrary MCP resource (text or binary blob with any MIME type) from <paramref name="serverId"/>
    /// for guest-initiated <c>resources/read</c> calls. Defaults to adapting <see cref="ReadResourceAsync"/>.
    /// </summary>
    async Task<McpAppResourceReadResult?> ReadRawResourceAsync(
        string serverId,
        string resourceUri,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await ReadResourceAsync(serverId, resourceUri, cancellationToken).ConfigureAwait(false);
        return snapshot is null
            ? null
            : new McpAppResourceReadResult(snapshot.ResourceUri, snapshot.MimeType, Text: snapshot.Html);
    }
}
