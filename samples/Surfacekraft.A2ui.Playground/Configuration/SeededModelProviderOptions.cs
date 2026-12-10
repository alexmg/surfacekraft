namespace Surfacekraft.A2ui.Playground.Configuration;

public sealed class SeededModelProviderOptions
{
    public string? Id { get; set; }
    public string? Label { get; set; }
    public string? Name { get; set; }
    public string? Endpoint { get; set; }
    public string? Model { get; set; }
    public string? ApiKey { get; set; }
    public string? ApiMode { get; set; }
    public string? Note { get; set; }
    public bool Enabled { get; set; } = true;
    public bool IsDefault { get; set; }
}
