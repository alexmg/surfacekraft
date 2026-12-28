using AGUI.Abstractions;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// Configuration options for <see cref="IntelligentUiWidgetAguiAgent"/>.
/// </summary>
public sealed class IntelligentUiWidgetAguiAgentOptions
{
    /// <summary>Gets or sets the exposed AG-UI agent name.</summary>
    public string Name { get; set; } = "default";

    /// <summary>Gets or sets the human-readable AG-UI agent description.</summary>
    public string Description { get; set; } = "Open Intelligent UI .NET Agent";

    /// <summary>Gets or sets optional base system instructions. When unset, <see cref="IntelligentUiPrompts.DefaultSystemPrompt"/> is used.</summary>
    public string? SystemPrompt { get; set; }

    /// <summary>
    /// Gets or sets the fallback design skill injected when the frontend does not provide one via AG-UI context.
    /// Defaults to <see cref="IntelligentUiPrompts.DefaultDesignSkill"/>.
    /// </summary>
    public string? DefaultDesignSkill { get; set; } = IntelligentUiPrompts.DefaultDesignSkill;

    /// <summary>
    /// When <see langword="true"/>, emits held <c>TOOL_CALL_START</c>, <c>TOOL_CALL_ARGS</c>, and
    /// <c>TOOL_CALL_END</c> events alongside <c>open-generative-ui</c> activity events (matching CopilotKit's
    /// <c>OpenGenerativeUIMiddleware</c> ordering). Defaults to <see langword="true"/>.
    /// </summary>
    public bool EmitToolCallEvents { get; set; } = true;

    /// <summary>
    /// When <see langword="true"/>, forwards <see cref="TextReasoningContent"/> updates as AG-UI
    /// <c>REASONING_*</c> events. Defaults to <see langword="true"/>.
    /// </summary>
    public bool EmitReasoningUpdates { get; set; } = true;

    /// <summary>
    /// When <see langword="true"/>, runs <see cref="IntelligentUiValidator"/> against completed payloads and logs
    /// warnings/errors (or retries in buffered mode when <see cref="MaxValidationRetries"/> &gt; 0).
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool ValidateOutput { get; set; } = true;

    /// <summary>
    /// Maximum number of retry attempts when a buffered <c>generateSandboxedUi</c> call fails static validation
    /// with one or more <see cref="IntelligentUiValidationSeverity.Error"/> findings. Defaults to <c>0</c>.
    /// </summary>
    public int MaxValidationRetries { get; set; }

    /// <summary>
    /// Optional factory creating a per-run <see cref="IToolArgsDeltaExtractor"/> to stream live
    /// tool-call argument fragments from provider-specific <see cref="ChatResponseUpdate.RawRepresentation"/>.
    /// Defaults to <see cref="OpenAiToolArgsDeltaExtractor"/>.
    /// </summary>
    public Func<IToolArgsDeltaExtractor>? ToolArgsDeltaExtractorFactory { get; set; } =
        static () => new OpenAiToolArgsDeltaExtractor();

    /// <summary>
    /// Optional delegate configuring per-run <see cref="ChatOptions"/> (for example, attaching backend
    /// data tools, MCP tools, or overriding model selection).
    /// </summary>
    public Action<RunAgentInput?, ChatOptions>? ConfigureChatOptions { get; set; }

    /// <summary>Gets or sets the maximum number of trailing AG-UI history messages included in conversation context.</summary>
    public int MaxHistoryMessages { get; set; } = AguiConversationInspector.DefaultMaxHistoryMessages;

    /// <summary>Gets or sets the maximum character length retained for extracted user prompt text.</summary>
    public int MaxPromptChars { get; set; } = AguiConversationInspector.DefaultMaxPromptChars;

    /// <summary>Optional factory creating a per-run <see cref="IIntelligentUiRunObserver"/> for custom AG-UI telemetry or audit events.</summary>
    public Func<RunAgentInput?, IIntelligentUiRunObserver?>? RunObserverFactory { get; set; }

    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Name);
        ArgumentOutOfRangeException.ThrowIfNegative(MaxValidationRetries);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(MaxHistoryMessages, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(MaxPromptChars, 0);
    }
}
