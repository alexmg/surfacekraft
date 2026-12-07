using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Transformers.Macros;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Configuration options for <see cref="A2uiChatClient"/>.
/// </summary>
public sealed class A2uiChatClientOptions
{
    /// <summary>
    /// Application-scoped <see cref="A2uiGenerator"/> used to negotiate catalogs and create per-request processors.
    /// Optional if <see cref="ProcessorFactory"/> is provided.
    /// </summary>
    public A2uiGenerator? Generator { get; set; }

    /// <summary>
    /// Custom factory for creating an <see cref="A2uiRequestProcessor"/> per attempt/format.
    /// Takes precedence over <see cref="Generator"/> when set.
    /// </summary>
    public Func<A2uiRequestContext, A2uiRequestProcessor>? ProcessorFactory { get; set; }

    /// <summary>
    /// Default renderer capabilities JSON passed to <see cref="A2uiGenerator.CreateProcessor"/> when not
    /// overridden per request. When null, capabilities are synthesized from <see cref="Generator"/> catalogs.
    /// </summary>
    public JsonNode? DefaultRendererCapabilities { get; set; }

    /// <summary>
    /// Default inference format when not overridden via <see cref="A2uiChatRequestOptions"/>.
    /// Defaults to <see cref="A2uiInferenceFormat.Express"/>.
    /// </summary>
    public A2uiInferenceFormat DefaultFormat { get; set; } = A2uiInferenceFormat.Express;

    /// <summary>
    /// Optional static default surface ID. When null, <see cref="SurfaceIdGenerator"/> is invoked per request.
    /// </summary>
    public string? DefaultSurfaceId { get; set; }

    /// <summary>
    /// Generates a fresh surface ID when neither <see cref="A2uiChatRequestOptions.SurfaceId"/> nor
    /// <see cref="DefaultSurfaceId"/> is set.
    /// </summary>
    public Func<string> SurfaceIdGenerator { get; set; } = () => $"ui-{Guid.NewGuid().ToString("N")[..6]}";

    /// <summary>
    /// Whether to automatically inject <see cref="A2uiRequestProcessor.PromptSnippet"/> into the system prompt.
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool InjectPromptSnippet { get; set; } = true;

    /// <summary>
    /// Optional delegate to customize how <see cref="A2uiRequestProcessor.PromptSnippet"/> is embedded in the system prompt.
    /// </summary>
    public Func<A2uiPromptContext, string>? SystemPromptBuilder { get; set; }

    /// <summary>
    /// Optional delegate to adapt the outgoing message list for a given format/attempt (e.g., adjusting prior-surface tag hints on fallback).
    /// </summary>
    public Func<IReadOnlyList<ChatMessage>, A2uiRequestContext, IReadOnlyList<ChatMessage>>? AttemptMessagesTransformer { get; set; }

    /// <summary>
    /// Maximum number of compile/validation retries per format after the initial attempt fails.
    /// Defaults to <c>1</c> (up to 2 attempts per format).
    /// </summary>
    public int MaxCompileRetries { get; set; } = 1;

    /// <summary>
    /// When <c>true</c> and <see cref="A2uiInferenceFormat.Express"/> fails after retries,
    /// automatically retries using <see cref="A2uiInferenceFormat.DirectJson"/>. Defaults to <c>true</c>.
    /// </summary>
    public bool EnableExpressToDirectJsonFallback { get; set; } = true;

    /// <summary>
    /// When <c>true</c>, treats a response containing zero compiled A2UI components as a validation failure
    /// eligible for retry/fallback. Defaults to <c>true</c>.
    /// </summary>
    public bool RequireComponents { get; set; } = true;

    /// <summary>
    /// Whether A2UI blocks are wrapped in sentinel tags (<c>&lt;a2ui&gt;</c> / <c>&lt;a2ui-json&gt;</c>).
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool Wrapped { get; set; } = true;

    /// <summary>
    /// Behavior passed to <see cref="A2uiRequestProcessor.OpenStream"/> after a rejected block (<c>"continue"</c> or <c>"end"</c>).
    /// Defaults to <c>"continue"</c>.
    /// </summary>
    public string AfterRejectedBlock { get; set; } = "continue";

    /// <summary>
    /// Optional delegate to customize the corrective user message appended before a compile retry.
    /// </summary>
    public Func<A2uiRetryPromptContext, string>? RetryPromptBuilder { get; set; }

    /// <summary>
    /// Optional <see cref="MacroExpander"/> applied automatically to compiled A2UI messages before emission.
    /// </summary>
    public MacroExpander? MacroExpander { get; set; }

    /// <summary>
    /// Optional custom post-processor invoked on compiled A2UI messages (after <see cref="MacroExpander"/>, if any).
    /// </summary>
    public Func<IReadOnlyList<JsonObject>, A2uiRequestContext, IReadOnlyList<JsonObject>>? MessagePostProcessor { get; set; }

    /// <summary>
    /// When <c>true</c>, emits <see cref="A2uiRawDeltaContent"/> for each raw model text chunk so callers can
    /// inspect raw Express statements as they stream. Defaults to <c>false</c>.
    /// </summary>
    public bool EmitRawTextDeltas { get; set; }

    /// <summary>
    /// When <c>true</c>, emits <see cref="A2uiLifecycleContent"/> milestones in the response stream.
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool EmitLifecycleEvents { get; set; } = true;

    /// <summary>
    /// Optional logger factory for structured <see cref="A2uiChatClient"/> logging.
    /// </summary>
    public ILoggerFactory? LoggerFactory { get; set; }

    /// <summary>Creates a copy of this options instance, deep-cloning <see cref="DefaultRendererCapabilities"/>.</summary>
    public A2uiChatClientOptions Clone() => new()
    {
        Generator = Generator,
        ProcessorFactory = ProcessorFactory,
        DefaultRendererCapabilities = DefaultRendererCapabilities?.DeepClone(),
        DefaultFormat = DefaultFormat,
        DefaultSurfaceId = DefaultSurfaceId,
        SurfaceIdGenerator = SurfaceIdGenerator,
        InjectPromptSnippet = InjectPromptSnippet,
        SystemPromptBuilder = SystemPromptBuilder,
        AttemptMessagesTransformer = AttemptMessagesTransformer,
        MaxCompileRetries = MaxCompileRetries,
        EnableExpressToDirectJsonFallback = EnableExpressToDirectJsonFallback,
        RequireComponents = RequireComponents,
        Wrapped = Wrapped,
        AfterRejectedBlock = AfterRejectedBlock,
        RetryPromptBuilder = RetryPromptBuilder,
        MacroExpander = MacroExpander,
        MessagePostProcessor = MessagePostProcessor,
        EmitRawTextDeltas = EmitRawTextDeltas,
        EmitLifecycleEvents = EmitLifecycleEvents,
        LoggerFactory = LoggerFactory,
    };

    internal void Validate()
    {
        if (Generator is null && ProcessorFactory is null)
        {
            throw new InvalidOperationException(
                $"Either {nameof(Generator)} or {nameof(ProcessorFactory)} must be configured on {nameof(A2uiChatClientOptions)}.");
        }

        if (MaxCompileRetries < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxCompileRetries), MaxCompileRetries, "MaxCompileRetries cannot be negative.");
        }

        if (SurfaceIdGenerator is null)
        {
            throw new InvalidOperationException($"{nameof(SurfaceIdGenerator)} cannot be null.");
        }
    }
}
