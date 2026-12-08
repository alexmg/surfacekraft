namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpMaskedEntry(
    string Key,
    string Value,
    bool IsSecret,
    bool HasValue);
