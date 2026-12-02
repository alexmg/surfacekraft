using System.Diagnostics;
using A2ui.Extensions.AI;
using AGUI.Abstractions;

namespace A2ui.Hosting.AgUi;

/// <summary>
/// Per-run metadata passed to <see cref="IA2uiAguiRunObserver"/> callbacks during an
/// <see cref="A2uiAguiAgent"/> execution.
/// </summary>
public sealed class A2uiAguiRunContext
{
    public required string ThreadId { get; init; }
    public required string RunId { get; init; }
    public required string SurfaceId { get; init; }
    public required string CatalogId { get; init; }
    public required bool IsUpdate { get; init; }
    public required A2uiInferenceFormat RequestedFormat { get; init; }
    public RunAgentInput? RunInput { get; init; }
    public required Stopwatch RunStopwatch { get; init; }
}
