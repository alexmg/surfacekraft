namespace Surfacekraft.A2ui.Playground.Mcp;

public interface IMcpClientHandle : IAsyncDisposable
{
    IReadOnlyList<McpDiscoveredTool> Tools { get; }
    IReadOnlyList<string> Warnings { get; }
}
