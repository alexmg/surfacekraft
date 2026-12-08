namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpTestConnectionResult(
    bool Ok,
    string? Error,
    long DurationMs,
    IReadOnlyList<McpToolInfo> Tools,
    IReadOnlyList<string> Warnings);
