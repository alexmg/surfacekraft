namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Wire-protocol constants for CopilotKit / Open Intelligent UI (<c>open-generative-ui</c>).
/// </summary>
public static class IntelligentUiConstants
{
    /// <summary>AG-UI wire <c>activityType</c> used for CopilotKit-compatible Intelligent UI activity events.</summary>
    public const string ActivityType = "open-generative-ui";

    /// <summary>Canonical tool name invoked by agents to emit sandboxed HTML/CSS/JS widgets.</summary>
    public const string ToolName = "generateSandboxedUi";

    /// <summary>AG-UI custom event name emitted by <see cref="IntelligentUiAguiAgent"/> when reporting a turn's routing decision.</summary>
    public const string RoutingEventName = "surfacekraft.routing";

    /// <summary>
    /// <see cref="Microsoft.Extensions.AI.ChatOptions.AdditionalProperties"/> key used by
    /// <see cref="IntelligentUiAguiAgent"/> to pass a turn's <see cref="PresentationDecision"/> to <see cref="IntelligentUiWidgetAguiAgent"/>.
    /// </summary>
    public const string RoutingDecisionPropertyKey = "surfacekraft.intelligent_ui.routing_decision";

    /// <summary>Default initial iframe height in pixels when omitted by the model.</summary>
    public const double DefaultInitialHeight = 480;

    /// <summary>Minimum permitted sandbox height in pixels.</summary>
    public const double MinInitialHeight = 50;

    /// <summary>Maximum permitted sandbox height in pixels.</summary>
    public const double MaxInitialHeight = 4000;

    /// <summary>
    /// Formats the canonical AG-UI activity <c>messageId</c> corresponding to a <paramref name="toolCallId"/>
    /// (<c>{toolCallId}-activity</c>), matching <c>@copilotkit/shared</c>'s <c>OpenGenerativeUIMiddleware</c>.
    /// </summary>
    public static string FormatActivityMessageId(string toolCallId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolCallId);
        return $"{toolCallId}-activity";
    }
}
