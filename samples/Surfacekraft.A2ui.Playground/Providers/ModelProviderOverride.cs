using Surfacekraft.A2ui.Playground.Configuration;

namespace Surfacekraft.A2ui.Playground.Providers;

public sealed class ModelProviderOverride
{
    public bool? Enabled { get; set; }
    public OpenAiApiMode? ApiMode { get; set; }
    public string? Note { get; set; }
}
