using Surfacekraft.A2ui.Playground.Configuration;

namespace Surfacekraft.A2ui.Playground.Providers;

public sealed record ModelProviderTestResult(
    bool Ok,
    string? Error,
    long DurationMs,
    string? Model,
    OpenAiApiMode ApiMode,
    string? EndpointDisplay,
    string? ReplyPreview = null);
