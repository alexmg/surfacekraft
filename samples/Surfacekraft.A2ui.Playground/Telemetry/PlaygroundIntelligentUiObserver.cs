using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.Agents.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.IntelligentUi;
using Surfacekraft.IntelligentUi.Hosting.AgUi;

namespace Surfacekraft.A2ui.Playground.Telemetry;

/// <summary>
/// Playground <see cref="IIntelligentUiRunObserver"/> emitting <c>a2ui.pipeline</c> AG-UI custom events
/// (<c>iui:validation</c> and <c>iui:widget</c>) so Intelligent UI guardrail findings and widget generation
/// timings appear in the Run tab alongside A2UI telemetry.
/// </summary>
internal sealed class PlaygroundIntelligentUiObserver : IIntelligentUiRunObserver
{
    public const string ValidationStage = "iui:validation";
    public const string WidgetStage = "iui:widget";

    public IEnumerable<AgentResponseUpdate> OnWidgetValidation(
        string threadId,
        string runId,
        string toolCallId,
        IReadOnlyList<IntelligentUiValidationIssue> issues)
    {
        var list = new JsonArray();
        foreach (var issue in issues)
        {
            list.Add((JsonNode)new JsonObject
            {
                ["code"] = issue.Code,
                ["severity"] = issue.Severity.ToString().ToLowerInvariant(),
                ["message"] = issue.Message,
            });
        }

        yield return Pipeline(ValidationStage, new JsonObject
        {
            ["toolCallId"] = toolCallId,
            ["issues"] = list,
        });
    }

    public IEnumerable<AgentResponseUpdate> OnWidgetCompleted(
        string threadId,
        string runId,
        IntelligentUiPayloadContent payload,
        TimeSpan elapsed)
    {
        yield return Pipeline(WidgetStage, new JsonObject
        {
            ["toolCallId"] = payload.ToolCallId,
            ["streamed"] = payload.WasStreamed,
            ["title"] = payload.Payload.Title,
            ["htmlChars"] = payload.Payload.Html?.Length ?? 0,
            ["ms"] = (long)elapsed.TotalMilliseconds,
        });
    }

    private static AgentResponseUpdate Pipeline(string stage, JsonObject detail)
    {
        detail["stage"] = stage;
        return A2uiSurfaceEmitter.CustomEvent(PlaygroundPipelineObserver.PipelineEventName, detail);
    }
}
