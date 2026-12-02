using System.Text.Json.Nodes;
using A2ui.Extensions.AI;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace A2ui.Hosting.AgUi;

/// <summary>
/// Optional lifecycle observer for <see cref="A2uiAguiAgent"/> runs that can emit application-specific
/// AG-UI <see cref="AgentResponseUpdate"/> events (such as custom telemetry or pipeline events).
/// </summary>
public interface IA2uiAguiRunObserver
{
    IEnumerable<AgentResponseUpdate> OnRunStarting(A2uiAguiRunContext context) => [];

    IEnumerable<AgentResponseUpdate> OnLifecycle(A2uiAguiRunContext context, A2uiLifecycleContent lifecycle) => [];

    IEnumerable<AgentResponseUpdate> OnToolCall(A2uiAguiRunContext context, FunctionCallContent call) => [];

    IEnumerable<AgentResponseUpdate> OnToolResult(A2uiAguiRunContext context, FunctionResultContent result) => [];

    IEnumerable<AgentResponseUpdate> OnRawTextDelta(A2uiAguiRunContext context, A2uiRawDeltaContent delta) => [];

    IEnumerable<AgentResponseUpdate> OnMessagesReceived(A2uiAguiRunContext context, A2uiMessagesContent content) => [];

    IEnumerable<AgentResponseUpdate> OnSurfacePainted(
        A2uiAguiRunContext context,
        int componentCount,
        bool progressive,
        bool isUpdate) => [];

    IEnumerable<AgentResponseUpdate> OnRunFailed(
        A2uiAguiRunContext context,
        A2uiChatResult? result,
        string errorMessage) => [];

    IEnumerable<AgentResponseUpdate> OnRunCompleted(
        A2uiAguiRunContext context,
        A2uiChatResult result,
        IReadOnlyList<JsonObject> finalComponents,
        JsonObject finalData) => [];

    IEnumerable<AgentResponseUpdate> OnRunFinished(A2uiAguiRunContext context, bool succeeded) => [];
}
