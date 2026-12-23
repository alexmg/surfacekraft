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

    /// <summary>Reads a resource (including <c>ui://</c> HTML bundles) from <paramref name="serverId"/>.</summary>
    Task<McpAppResourceSnapshot?> ReadResourceAsync(
        string serverId,
        string resourceUri,
        CancellationToken cancellationToken = default);
}
