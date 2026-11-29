using System.Text.Json.Nodes;
using A2ui.AgentSdk.Processor;
using A2ui.AgentSdk.Transformers.Macros;
using A2ui.AgentSdk.Utils;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace A2ui.Extensions.AI;

/// <summary>
/// Well-known <see cref="AdditionalPropertiesDictionary"/> keys used by <see cref="A2uiChatClient"/>.
/// </summary>
public static class A2uiChatProperties
{
    /// <summary>
    /// Key in <see cref="ChatOptions.AdditionalProperties"/> holding per-request <see cref="A2uiChatRequestOptions"/>.
    /// </summary>
    public const string RequestOptionsKey = "a2ui.request_options";

    /// <summary>
    /// Key in <see cref="ChatResponse.AdditionalProperties"/> and <see cref="ChatResponseUpdate.AdditionalProperties"/>
    /// holding the final <see cref="A2uiChatResult"/>.
    /// </summary>
    public const string ResultKey = "a2ui.result";
}

/// <summary>
/// Context passed to custom processor factories, message post-processors, and attempt message transformers.
/// </summary>
public sealed record A2uiRequestContext(
    string SurfaceId,
    A2uiInferenceFormat Format,
    JsonNode? RendererCapabilities,
    RendererState? RendererState,
    int Attempt,
    bool IsFallback,
    ChatOptions? ChatOptions);

/// <summary>
/// Context passed to <see cref="A2uiChatClientOptions.SystemPromptBuilder"/> when composing the A2UI system prompt.
/// </summary>
public sealed record A2uiPromptContext(
    string PromptSnippet,
    string SurfaceId,
    A2uiInferenceFormat Format,
    string? ExistingSystemPrompt,
    A2uiRequestProcessor Processor);

/// <summary>
/// Context passed to <see cref="A2uiChatClientOptions.RetryPromptBuilder"/> after a compilation or validation failure.
/// </summary>
public sealed record A2uiRetryPromptContext(
    A2uiInferenceFormat Format,
    string SurfaceId,
    string ErrorMessage,
    string RawReply,
    int FailedAttempt,
    int NextAttempt);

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

/// <summary>
/// Per-request overrides passed through <see cref="ChatOptions.AdditionalProperties"/> via
/// <see cref="A2uiChatExtensions.WithA2ui(ChatOptions, A2uiChatRequestOptions)"/>.
/// </summary>
public sealed class A2uiChatRequestOptions
{
    public string? SurfaceId { get; set; }
    public A2uiInferenceFormat? Format { get; set; }
    public JsonNode? RendererCapabilities { get; set; }
    public RendererState? RendererState { get; set; }
    public int? MaxCompileRetries { get; set; }
    public bool? EnableExpressToDirectJsonFallback { get; set; }
    public bool? RequireComponents { get; set; }
    public bool? InjectPromptSnippet { get; set; }
    public bool? EmitRawTextDeltas { get; set; }
    public bool? EmitLifecycleEvents { get; set; }
    public Func<A2uiPromptContext, string>? SystemPromptBuilder { get; set; }
    public Func<IReadOnlyList<ChatMessage>, A2uiRequestContext, IReadOnlyList<ChatMessage>>? AttemptMessagesTransformer { get; set; }
}

/// <summary>
/// Convenience extensions for attaching per-request A2UI options and reading A2UI outputs from
/// <see cref="ChatOptions"/>, <see cref="ChatResponse"/>, and <see cref="ChatResponseUpdate"/>.
/// </summary>
public static class A2uiChatExtensions
{
    public static ChatOptions WithA2ui(this ChatOptions options, A2uiChatRequestOptions requestOptions)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(requestOptions);

        options.AdditionalProperties ??= new AdditionalPropertiesDictionary();
        options.AdditionalProperties[A2uiChatProperties.RequestOptionsKey] = requestOptions;
        return options;
    }

    public static ChatOptions WithA2ui(this ChatOptions options, Action<A2uiChatRequestOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configure);

        var requestOptions = options.TryGetA2uiOptions(out var existing) && existing is not null
            ? existing
            : new A2uiChatRequestOptions();
        configure(requestOptions);
        return options.WithA2ui(requestOptions);
    }

    public static bool TryGetA2uiOptions(this ChatOptions? options, out A2uiChatRequestOptions? requestOptions)
    {
        if (options?.AdditionalProperties is { } props &&
            props.TryGetValue(A2uiChatProperties.RequestOptionsKey, out var value) &&
            value is A2uiChatRequestOptions typed)
        {
            requestOptions = typed;
            return true;
        }

        requestOptions = null;
        return false;
    }

    public static A2uiChatResult? GetA2uiResult(this ChatResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        if (response.AdditionalProperties is { } props &&
            props.TryGetValue(A2uiChatProperties.ResultKey, out var val) &&
            val is A2uiChatResult result)
        {
            return result;
        }

        for (var i = response.Messages.Count - 1; i >= 0; i--)
        {
            var content = response.Messages[i].Contents.OfType<A2uiResultContent>().LastOrDefault();
            if (content is not null)
            {
                return content.Result;
            }
        }

        return null;
    }

    public static IReadOnlyList<JsonObject> GetA2uiMessages(this ChatResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        var result = response.GetA2uiResult();
        if (result is not null)
        {
            return result.Messages;
        }

        var messages = new List<JsonObject>();
        foreach (var msg in response.Messages)
        {
            foreach (var content in msg.Contents.OfType<A2uiMessagesContent>())
            {
                messages.AddRange(content.Messages);
            }
        }

        return messages;
    }

    public static A2uiChatResult? GetA2uiResult(this ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        if (update.AdditionalProperties is { } props &&
            props.TryGetValue(A2uiChatProperties.ResultKey, out var val) &&
            val is A2uiChatResult result)
        {
            return result;
        }

        return update.Contents.OfType<A2uiResultContent>().LastOrDefault()?.Result;
    }

    public static IReadOnlyList<JsonObject> GetA2uiMessages(this ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        var messages = new List<JsonObject>();
        foreach (var content in update.Contents.OfType<A2uiMessagesContent>())
        {
            messages.AddRange(content.Messages);
        }

        return messages;
    }
}
