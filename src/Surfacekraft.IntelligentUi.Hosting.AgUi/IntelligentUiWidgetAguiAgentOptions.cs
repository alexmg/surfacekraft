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
    /// Maximum number of retry attempts when a <c>generateSandboxedUi</c> call fails static validation
    /// with one or more <see cref="IntelligentUiValidationSeverity.Error"/> findings. Defaults to <c>0</c>.
    /// </summary>
    public int MaxValidationRetries { get; set; }

    /// <summary>
    /// When <see langword="true"/> and <see cref="MaxValidationRetries"/> &gt; 0, automatically retries streamed
    /// <c>generateSandboxedUi</c> calls that finish with critical validation errors (<c>IUI001</c>–<c>IUI004</c>
    /// or <c>IUI007</c>) and emits a replacement <c>ACTIVITY_SNAPSHOT</c> (<c>Replace = true</c>) on the same
    /// activity message ID. Defaults to <see langword="false"/>.
    /// </summary>
    public bool RetryOnStreamedValidationError { get; set; }

    /// <summary>
    /// Optional server-side CSP and ES importmap policy used for <c>IUI007</c> validation and emitted as
    /// metadata on <c>open-generative-ui</c> snapshots.
    /// </summary>
    public IntelligentUiCspOptions? CspOptions { get; set; }

    /// <summary>
    /// Optional registry of typed server-mediated host functions advertised in system instructions and
    /// snapshot metadata for <c>Websandbox.connection.remote.*</c>.
    /// </summary>
    public IntelligentUiHostFunctionRegistry? HostFunctions { get; set; }

    /// <summary>
    /// Route prefix where <see cref="IntelligentUiSandboxEndpointExtensions.MapIntelligentUiSandboxEndpoints"/>
    /// is mounted. Defaults to <see cref="IntelligentUiSandboxEndpointExtensions.DefaultRoutePrefix"/>.
    /// </summary>
    public string SandboxEndpointPrefix { get; set; } = IntelligentUiSandboxEndpointExtensions.DefaultRoutePrefix;

    /// <summary>
    /// When <see langword="true"/>, follow-up widget edit prompts include a bounded snapshot of the prior
    /// <c>open-generative-ui</c> widget's HTML/CSS/JS source so the model can iterate cleanly.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool RecallPriorWidgetSourceOnEdit { get; set; }

    /// <summary>Maximum character budget for recalled prior widget source when <see cref="RecallPriorWidgetSourceOnEdit"/> is enabled. Defaults to 8192.</summary>
    public int MaxPriorWidgetSourceChars { get; set; } = 8_192;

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
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(MaxPriorWidgetSourceChars, 0);
    }
}
