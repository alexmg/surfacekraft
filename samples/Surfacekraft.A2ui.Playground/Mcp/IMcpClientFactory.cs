namespace Surfacekraft.A2ui.Playground.Mcp;

public interface IMcpClientFactory
{
    Task<IMcpClientHandle> ConnectAsync(
        McpServerDefinition definition,
        TimeSpan connectTimeout,
        TimeSpan toolTimeout,
        CancellationToken cancellationToken = default);
}
