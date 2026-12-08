namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed class McpKeyValueInput
{
    public string Key { get; set; } = string.Empty;
    public string? Value { get; set; }
    public bool? IsSecret { get; set; }
    public bool KeepExisting { get; set; }
}
