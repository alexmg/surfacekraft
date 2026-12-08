namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpImportPreviewItem(
    string Id,
    string Name,
    McpTransportKind Transport,
    McpHttpMode HttpMode,
    string Summary,
    bool Exists,
    McpServerOrigin? ExistingOrigin,
    string Action);
