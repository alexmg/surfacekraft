using Microsoft.Agents.AI;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// Optional lifecycle observer for <see cref="IntelligentUiAguiAgent"/> and
/// <see cref="IntelligentUiWidgetAguiAgent"/> runs that can emit application-specific AG-UI
/// <see cref="AgentResponseUpdate"/> events or record custom telemetry.
/// </summary>
public interface IIntelligentUiRunObserver
{
    /// <summary>Called after a presentation routing decision is resolved for the turn.</summary>
    IEnumerable<AgentResponseUpdate> OnRoutingDecided(
        string threadId,
        string runId,
        PresentationDecision decision,
        TimeSpan elapsed) => [];

    /// <summary>Called when static sandbox validation reports one or more issues for a widget call.</summary>
    IEnumerable<AgentResponseUpdate> OnWidgetValidation(
        string threadId,
        string runId,
        string toolCallId,
        IReadOnlyList<IntelligentUiValidationIssue> issues) => [];

    /// <summary>Called when a widget generation completes (either streamed or buffered).</summary>
    IEnumerable<AgentResponseUpdate> OnWidgetCompleted(
        string threadId,
        string runId,
        IntelligentUiPayloadContent payload,
        TimeSpan elapsed) => [];
}
