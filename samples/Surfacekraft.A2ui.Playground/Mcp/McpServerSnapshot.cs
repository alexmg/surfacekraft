namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpServerSnapshot(
    string Id,
    string Name,
    McpServerOrigin Origin,
    McpTransportKind Transport,
    McpHttpMode HttpMode,
    bool Enabled,
    McpCatalogScope CatalogScope,
    McpServerConnectionStatus Status,
    string? StatusMessage,
    string? Command,
    IReadOnlyList<string> Args,
    string? WorkingDirectory,
    IReadOnlyList<McpMaskedEntry> Env,
    string? Url,
    IReadOnlyList<McpMaskedEntry> Headers,
    string? Instructions,
    IReadOnlyList<McpToolInfo> Tools,
    int EnabledToolCount,
    int TotalToolCount,
    DateTimeOffset? LastConnectedAt,
    string? WorkspaceSummary = null);
