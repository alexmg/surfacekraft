namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpRegistrySnapshot(
    bool AllowStdio,
    int ConnectTimeoutSeconds,
    int ToolTimeoutSeconds,
    string ConfigPath,
    IReadOnlyList<McpServerSnapshot> Servers);
