namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed class McpPersistedConfig
{
    public int Version { get; set; } = 1;
    public List<McpServerDefinition> Servers { get; set; } = [];
    public Dictionary<string, McpServerOverride> Overrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
