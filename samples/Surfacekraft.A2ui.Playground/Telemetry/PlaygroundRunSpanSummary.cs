
namespace Surfacekraft.A2ui.Playground.Telemetry;

internal sealed record PlaygroundRunSpanSummary(
    string? TraceId,
    IReadOnlyList<PlaygroundSpanStageSummary> Stages);
