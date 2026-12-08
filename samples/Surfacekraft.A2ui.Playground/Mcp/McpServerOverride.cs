namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed class McpServerOverride
{
    public bool? Enabled { get; set; }
    public McpCatalogScope? CatalogScope { get; set; }
    public HashSet<string>? DisabledTools { get; set; }
    public string? Instructions { get; set; }
}
