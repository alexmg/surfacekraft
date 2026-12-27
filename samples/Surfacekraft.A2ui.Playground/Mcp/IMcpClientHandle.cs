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

    Task<McpAppToolExecutionResult> CallToolAsync(
        string toolName,
        JsonObject? arguments,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new McpAppToolExecutionResult(null, IsError: true, ErrorMessage: "Direct MCP tool calls are not supported by this client handle."));
}
