using Surfacekraft.A2ui.Playground.Configuration;

namespace Surfacekraft.A2ui.Playground.Providers;

public sealed record ModelProviderSnapshot(
    string Id,
    string Label,
    ModelProviderOrigin Origin,
    string? Endpoint,
    string? EndpointDisplay,
    string? Model,
    string? ApiKey,
    bool HasApiKey,
    OpenAiApiMode ApiMode,
    string? Note,
    bool Enabled,
    bool IsDefault,
    bool Available,
    string? UnavailableReason);
