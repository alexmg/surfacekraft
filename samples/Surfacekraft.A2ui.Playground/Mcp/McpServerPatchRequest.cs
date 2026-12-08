namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed class McpServerPatchRequest
{
    public bool? Enabled { get; set; }
    public string? CatalogScope { get; set; }
    public List<string>? DisabledTools { get; set; }
    public string? Instructions { get; set; }
}
