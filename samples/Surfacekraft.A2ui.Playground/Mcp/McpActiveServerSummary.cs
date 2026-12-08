namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpActiveServerSummary(
    string Id,
    string Name,
    McpServerOrigin Origin,
    string? Instructions,
    IReadOnlyList<string> ExposedToolNames);
