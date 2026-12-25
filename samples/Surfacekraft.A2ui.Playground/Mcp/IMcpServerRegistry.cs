namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Unified registry over built-in (Glider), seeded (<c>appsettings.json</c>), and user-configured
/// MCP servers powering the Playground UI, agent tool attachment, and telemetry attribution.
/// </summary>
public interface IMcpServerRegistry
{
    McpRegistrySnapshot GetSnapshot();

    McpActiveToolset GetActiveToolset(string catalogId, bool includeMcpApps = true);

    McpToolAttribution? ResolveToolAttribution(string catalogId, string exposedToolName);

    Task<McpServerSnapshot> AddServerAsync(McpServerUpsertRequest request, CancellationToken cancellationToken = default);

    Task<McpServerSnapshot> UpdateServerAsync(string id, McpServerUpsertRequest request, CancellationToken cancellationToken = default);

    Task<McpServerSnapshot> PatchServerAsync(string id, McpServerPatchRequest request, CancellationToken cancellationToken = default);

    Task<bool> DeleteServerAsync(string id, CancellationToken cancellationToken = default);

    Task<McpServerSnapshot> ReconnectServerAsync(string id, CancellationToken cancellationToken = default);

    Task<McpTestConnectionResult> TestConnectionAsync(McpServerUpsertRequest request, string? existingServerId = null, CancellationToken cancellationToken = default);

    Task<McpImportJsonResult> ImportJsonAsync(McpImportJsonRequest request, CancellationToken cancellationToken = default);
}
