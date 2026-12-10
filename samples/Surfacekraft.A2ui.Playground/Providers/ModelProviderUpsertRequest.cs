namespace Surfacekraft.A2ui.Playground.Providers;

public sealed class ModelProviderUpsertRequest
{
    public string? Id { get; set; }
    public string? Label { get; set; }
    public string? Endpoint { get; set; }
    public string? Model { get; set; }
    public string? ApiKey { get; set; }
    public bool KeepExistingApiKey { get; set; }
    public string? ApiMode { get; set; }
    public string? Note { get; set; }
    public bool? Enabled { get; set; }
    public bool? IsDefault { get; set; }
}
