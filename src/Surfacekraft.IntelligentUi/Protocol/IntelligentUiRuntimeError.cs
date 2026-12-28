namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Structured client-reported runtime script error sent via <c>forwardedProps.intelligentUi.runtimeError</c>
/// so <c>IntelligentUiWidgetAguiAgent</c> can construct targeted self-healing repair prompts.
/// </summary>
/// <param name="ErrorMessage">The runtime error message captured inside the sandbox iframe.</param>
/// <param name="WidgetMessageId">Optional AG-UI activity message ID of the failing widget.</param>
/// <param name="SourceSnippet">Optional short excerpt of the failing widget HTML/JS context.</param>
public sealed record IntelligentUiRuntimeError(
    string ErrorMessage,
    string? WidgetMessageId = null,
    string? SourceSnippet = null);
