
namespace Surfacekraft.A2ui.Playground.Configuration;

public sealed class CodeAnalyzerOptions
{
    public bool Enabled { get; set; } = true;
    public string? McpCommand { get; set; }
    public string? SolutionPath { get; set; }
    public string? CatalogPath { get; set; }
    public bool NoWatch { get; set; }
}
