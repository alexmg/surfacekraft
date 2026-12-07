using System.Diagnostics;
using Surfacekraft.A2ui.Extensions.AI;
using AGUI.Abstractions;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Per-run metadata passed to <see cref="IA2uiAguiRunObserver"/> callbacks during an
/// <see cref="A2uiAguiAgent"/> execution.
/// </summary>
public sealed class A2uiAguiRunContext
{
    /// <summary>Gets the AG-UI thread identifier for the active run.</summary>
    public required string ThreadId { get; init; }

    /// <summary>Gets the AG-UI run identifier for the active run.</summary>
    public required string RunId { get; init; }

    /// <summary>Gets the target A2UI surface identifier.</summary>
    public required string SurfaceId { get; init; }

    /// <summary>Gets the resolved A2UI catalog identifier for the run.</summary>
    public required string CatalogId { get; init; }

    /// <summary>Gets a value indicating whether this run updates an existing prior surface in place.</summary>
    public required bool IsUpdate { get; init; }

    /// <summary>Gets the initial <see cref="A2uiInferenceFormat"/> requested for the run.</summary>
    public required A2uiInferenceFormat RequestedFormat { get; init; }

    /// <summary>Gets the incoming AG-UI <see cref="RunAgentInput"/>, when available.</summary>
    public RunAgentInput? RunInput { get; init; }

    /// <summary>Gets the stopwatch started at the beginning of the run.</summary>
    public required Stopwatch RunStopwatch { get; init; }
}
