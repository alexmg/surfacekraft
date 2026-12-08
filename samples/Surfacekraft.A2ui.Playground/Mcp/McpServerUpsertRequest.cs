namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed class McpServerUpsertRequest
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Transport { get; set; }
    public string? HttpMode { get; set; }
    public bool? Enabled { get; set; }
    public string? CatalogScope { get; set; }

    public string? Command { get; set; }
    public List<string>? Args { get; set; }
    public string? WorkingDirectory { get; set; }
    public List<McpKeyValueInput>? Env { get; set; }

    public string? Url { get; set; }
    public List<McpKeyValueInput>? Headers { get; set; }

    public string? Instructions { get; set; }
    public List<string>? DisabledTools { get; set; }
}
