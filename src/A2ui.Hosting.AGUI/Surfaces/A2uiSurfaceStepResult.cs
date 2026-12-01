using Microsoft.Agents.AI;

namespace A2ui.Hosting.AGUI;

/// <summary>
/// Result of a progressive or final surface emission step.
/// </summary>
public sealed record A2uiSurfaceStepResult(
    IReadOnlyList<AgentResponseUpdate> Updates,
    bool FirstPaint,
    int ComponentCount);
