using Surfacekraft.A2ui.Playground.Configuration;

namespace Surfacekraft.A2ui.Playground.Providers;

public sealed record ModelChoiceSnapshot(
    string Id,
    string Label,
    string Note,
    bool Available,
    string? Reason,
    string? ProviderId,
    string? Model,
    OpenAiApiMode? ApiMode,
    ModelProviderOrigin? Origin,
    bool IsDefault);
