using System.Text.Json.Nodes;
using Surfacekraft.McpApps;

namespace Surfacekraft.A2ui.Playground.Mcp;

public interface IMcpClientHandle : IAsyncDisposable
{
    IReadOnlyList<McpDiscoveredTool> Tools { get; }
    IReadOnlyList<string> Warnings { get; }

    Task<McpAppResourceSnapshot?> ReadResourceAsync(
        string resourceUri,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<McpAppResourceSnapshot?>(null);

    async Task<McpAppResourceReadResult?> ReadRawResourceAsync(
        string resourceUri,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await ReadResourceAsync(resourceUri, cancellationToken).ConfigureAwait(false);
        return snapshot is null
            ? null
            : new McpAppResourceReadResult(snapshot.ResourceUri, snapshot.MimeType, Text: snapshot.Html);
    }

    Task<McpAppToolExecutionResult> CallToolAsync(
        string toolName,
        JsonObject? arguments,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new McpAppToolExecutionResult(null, IsError: true, ErrorMessage: "Direct MCP tool calls are not supported by this client handle."));

    /// <summary>
    /// Subscribes to the server's <c>notifications/resources/list_changed</c>; handles that cannot receive
    /// notifications return <see langword="null"/>.
    /// </summary>
    IAsyncDisposable? SubscribeResourceListChanged(Action onResourceListChanged) => null;
}
