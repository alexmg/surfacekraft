namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpToolInfo(
    string Name,
    string ExposedName,
    string? Title,
    string? Description,
    bool Enabled,
    bool? ReadOnlyHint,
    bool? DestructiveHint,
    bool? IdempotentHint,
    bool? OpenWorldHint,
    bool IsDryRunPreview = false,
    string? UiResourceUri = null);
