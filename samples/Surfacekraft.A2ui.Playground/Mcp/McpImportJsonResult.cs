namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpImportJsonResult(
    bool Ok,
    bool PreviewOnly,
    int ImportedCount,
    int OverwrittenCount,
    int SkippedCount,
    IReadOnlyList<McpImportPreviewItem> Items,
    IReadOnlyList<string> Warnings,
    string? Error = null);
