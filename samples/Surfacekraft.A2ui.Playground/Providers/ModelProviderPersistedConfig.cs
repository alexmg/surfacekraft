namespace Surfacekraft.A2ui.Playground.Providers;

public sealed class ModelProviderPersistedConfig
{
    public int Version { get; set; } = 1;
    public string? DefaultProviderId { get; set; }
    public List<ModelProviderDefinition> Providers { get; set; } = [];
    public Dictionary<string, ModelProviderOverride> Overrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
