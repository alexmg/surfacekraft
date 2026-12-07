using Microsoft.Agents.AI;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Result of a progressive or final surface emission step.
/// </summary>
public sealed record A2uiSurfaceStepResult(
    IReadOnlyList<AgentResponseUpdate> Updates,
    bool FirstPaint,
    int ComponentCount);
