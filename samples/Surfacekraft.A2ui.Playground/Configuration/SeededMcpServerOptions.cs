namespace Surfacekraft.A2ui.Playground.Configuration;

public sealed class SeededMcpServerOptions
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Transport { get; set; }
    public string? HttpTransportMode { get; set; }
    public bool Enabled { get; set; } = true;
    public string? CatalogScope { get; set; }
    public string? Command { get; set; }
    public List<string>? Args { get; set; }
    public string? WorkingDirectory { get; set; }
    public Dictionary<string, string>? Env { get; set; }
    public string? Url { get; set; }
    public Dictionary<string, string>? Headers { get; set; }
    public string? Instructions { get; set; }
    public List<string>? DisabledTools { get; set; }
}
