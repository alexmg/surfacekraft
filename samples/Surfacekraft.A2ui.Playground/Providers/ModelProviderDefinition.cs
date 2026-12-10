using Surfacekraft.A2ui.Playground.Configuration;

namespace Surfacekraft.A2ui.Playground.Providers;

public sealed class ModelProviderDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Endpoint { get; set; }
    public string? Model { get; set; }
    public string? ApiKey { get; set; }
    public OpenAiApiMode ApiMode { get; set; } = OpenAiApiMode.Chat;
    public string? Note { get; set; }
    public bool Enabled { get; set; } = true;

    public ModelProviderDefinition Clone() => new()
    {
        Id = Id,
        Label = Label,
        Endpoint = Endpoint,
        Model = Model,
        ApiKey = ApiKey,
        ApiMode = ApiMode,
        Note = Note,
        Enabled = Enabled,
    };
}
