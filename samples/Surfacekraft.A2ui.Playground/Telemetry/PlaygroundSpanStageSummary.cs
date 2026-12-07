
namespace Surfacekraft.A2ui.Playground.Telemetry;

internal sealed record PlaygroundSpanStageSummary(
    string Name,
    int Count,
    double DurationMs,
    double MaxMs,
    int Errors);
