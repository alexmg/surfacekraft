namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed class McpServerDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public McpTransportKind Transport { get; set; } = McpTransportKind.Stdio;
    public McpHttpMode HttpMode { get; set; } = McpHttpMode.Auto;
    public bool Enabled { get; set; } = true;
    public McpCatalogScope CatalogScope { get; set; } = McpCatalogScope.All;

    public string? Command { get; set; }
    public List<string> Args { get; set; } = [];
    public string? WorkingDirectory { get; set; }
    public Dictionary<string, string> Env { get; set; } = new(StringComparer.Ordinal);
    public HashSet<string> SecretEnvKeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string? Url { get; set; }
    public Dictionary<string, string> Headers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> SecretHeaderKeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string? Instructions { get; set; }
    public HashSet<string> DisabledTools { get; set; } = new(StringComparer.Ordinal);

    public McpServerDefinition Clone() => new()
    {
        Id = Id,
        Name = Name,
        Transport = Transport,
        HttpMode = HttpMode,
        Enabled = Enabled,
        CatalogScope = CatalogScope,
        Command = Command,
        Args = [.. Args],
        WorkingDirectory = WorkingDirectory,
        Env = new Dictionary<string, string>(Env, StringComparer.Ordinal),
        SecretEnvKeys = new HashSet<string>(SecretEnvKeys, StringComparer.OrdinalIgnoreCase),
        Url = Url,
        Headers = new Dictionary<string, string>(Headers, StringComparer.OrdinalIgnoreCase),
        SecretHeaderKeys = new HashSet<string>(SecretHeaderKeys, StringComparer.OrdinalIgnoreCase),
        Instructions = Instructions,
        DisabledTools = new HashSet<string>(DisabledTools, StringComparer.Ordinal),
    };
}
