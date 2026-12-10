using System.Text.Json.Nodes;
using Surfacekraft.A2ui.Extensions.AI;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Optional lifecycle observer for <see cref="A2uiAguiAgent"/> runs that can emit application-specific
/// AG-UI <see cref="AgentResponseUpdate"/> events (such as custom telemetry or pipeline events).
/// </summary>
public interface IA2uiAguiRunObserver
{
    /// <summary>Called when an AG-UI run begins, before invoking the inner chat client.</summary>
    IEnumerable<AgentResponseUpdate> OnRunStarting(A2uiAguiRunContext context) => [];

    /// <summary>Called when <see cref="A2uiChatClient"/> emits an <see cref="A2uiLifecycleContent"/> milestone.</summary>
    IEnumerable<AgentResponseUpdate> OnLifecycle(A2uiAguiRunContext context, A2uiLifecycleContent lifecycle) => [];

    /// <summary>Called when the inner model stream emits a <see cref="FunctionCallContent"/>.</summary>
    IEnumerable<AgentResponseUpdate> OnToolCall(A2uiAguiRunContext context, FunctionCallContent call) => [];

    /// <summary>Called when the inner model stream emits a <see cref="FunctionResultContent"/>.</summary>
    IEnumerable<AgentResponseUpdate> OnToolResult(A2uiAguiRunContext context, FunctionResultContent result) => [];

    /// <summary>Called when the inner model stream emits a <see cref="TextReasoningContent"/> update.</summary>
    IEnumerable<AgentResponseUpdate> OnReasoning(A2uiAguiRunContext context, TextReasoningContent reasoning) => [];

    /// <summary>Called when <see cref="A2uiChatClient"/> emits a raw model text delta chunk.</summary>
    IEnumerable<AgentResponseUpdate> OnRawTextDelta(A2uiAguiRunContext context, A2uiRawDeltaContent delta) => [];

    /// <summary>Called when <see cref="A2uiChatClient"/> emits compiled A2UI messages.</summary>
    IEnumerable<AgentResponseUpdate> OnMessagesReceived(A2uiAguiRunContext context, A2uiMessagesContent content) => [];

    /// <summary>Called the first time the surface paints components to the client during a run.</summary>
    IEnumerable<AgentResponseUpdate> OnSurfacePainted(
        A2uiAguiRunContext context,
        int componentCount,
        bool progressive,
        bool isUpdate) => [];

    /// <summary>Called when A2UI surface composition fails for the run.</summary>
    IEnumerable<AgentResponseUpdate> OnRunFailed(
        A2uiAguiRunContext context,
        A2uiChatResult? result,
        string errorMessage) => [];

    /// <summary>Called after the final surface state has been emitted for a succeeded run.</summary>
    IEnumerable<AgentResponseUpdate> OnRunCompleted(
        A2uiAguiRunContext context,
        A2uiChatResult result,
        IReadOnlyList<JsonObject> finalComponents,
        JsonObject finalData) => [];

    /// <summary>Called at the end of a non-cancelled run after completion or failure handling.</summary>
    IEnumerable<AgentResponseUpdate> OnRunFinished(A2uiAguiRunContext context, bool succeeded) => [];
}
