using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Transport-neutral <see cref="DelegatingChatClient"/> middleware for Open Intelligent UI.
/// Injects declaration-only <see cref="IntelligentUiToolDeclaration"/>, streams incremental
/// <see cref="IntelligentUiDeltaContent"/> updates from live <see cref="ToolArgsDeltaContent"/> fragments
/// via <see cref="IntelligentUiArgsParser"/> (falling back automatically to buffered
/// <see cref="FunctionCallContent"/>), runs <see cref="IntelligentUiValidator"/> with optional retries,
/// and emits <see cref="IntelligentUiPayloadContent"/> and <see cref="IntelligentUiValidationContent"/>.
/// </summary>
public sealed class IntelligentUiChatClient : DelegatingChatClient
{
    private static readonly IntelligentUiToolDeclaration DefaultToolDeclaration = new();

    private readonly IntelligentUiChatClientOptions _options;
    private readonly ILogger _logger;

    /// <summary>Initializes a new <see cref="IntelligentUiChatClient"/>.</summary>
    public IntelligentUiChatClient(
        IChatClient innerClient,
        IntelligentUiChatClientOptions? options = null,
        ILoggerFactory? loggerFactory = null)
        : base(innerClient)
    {
        _options = (options ?? new IntelligentUiChatClientOptions()).Clone();
        _options.Validate();

        var resolvedFactory = loggerFactory ?? _options.LoggerFactory;
        _logger = resolvedFactory is not null
            ? resolvedFactory.CreateLogger<IntelligentUiChatClient>()
            : NullLogger.Instance;
    }

    /// <inheritdoc />
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in GetStreamingResponseAsync(messages, options, cancellationToken)
            .ConfigureAwait(false))
        {
            updates.Add(update);
        }

        return updates.ToChatResponse();
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var conversation = messages.ToList();
        var effectiveOptions = PrepareChatOptions(options);
        var maxAttempts = 1 + _options.MaxValidationRetries;
        var widgetStopwatch = Stopwatch.StartNew();
        using var activity = IntelligentUiDiagnostics.ActivitySource.StartActivity("intelligent_ui.widget");
        activity?.SetTag("intelligent_ui.max_retries", _options.MaxValidationRetries);

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var extractor = CompositeToolArgsDeltaExtractor.FromFactories(
                _options.ExtractorFactories,
                _options.IncludeJsonElementExtractor);
            var knownToolNames = new Dictionary<string, string>(StringComparer.Ordinal);
            var activeCalls = new Dictionary<string, ActiveCall>(StringComparer.Ordinal);
            string? retryFeedback = null;

            await foreach (var update in InnerClient
                .GetStreamingResponseAsync(conversation, effectiveOptions, cancellationToken)
                .ConfigureAwait(false))
            {
                var emittedContents = new List<AIContent>();

                // 1. Extract live tool-call argument deltas (from direct content or RawRepresentation plugins).
                foreach (var delta in extractor.Extract(update))
                {
                    if (!string.IsNullOrEmpty(delta.ToolName))
                    {
                        knownToolNames[delta.CallId] = delta.ToolName;
                    }

                    if (!knownToolNames.TryGetValue(delta.CallId, out var toolName) ||
                        !IsGenerateSandboxedUi(toolName))
                    {
                        continue;
                    }

                    if (!activeCalls.TryGetValue(delta.CallId, out var activeCall))
                    {
                        activeCall = new ActiveCall(delta.CallId);
                        activeCalls[delta.CallId] = activeCall;
                    }

                    // Preserve the raw delta content so downstream AG-UI hosts can emit held TOOL_CALL_ARGS if desired.
                    emittedContents.Add(new ToolArgsDeltaContent(delta.CallId, toolName, delta.ArgumentsDelta, delta.IsCompleted));

                    if (!string.IsNullOrEmpty(delta.ArgumentsDelta))
                    {
                        foreach (var parsedDelta in activeCall.Parser.Write(delta.ArgumentsDelta))
                        {
                            emittedContents.Add(new IntelligentUiDeltaContent(parsedDelta));
                        }
                    }

                    if (delta.IsCompleted && !activeCall.Completed)
                    {
                        CompleteStreamCall(activeCall, emittedContents);
                    }
                }

                // 2. Forward standard AIContent items and handle completed FunctionCallContent.
                foreach (var content in update.Contents)
                {
                    if (content is ToolArgsDeltaContent)
                    {
                        // Already processed above.
                        continue;
                    }

                    if (content is FunctionCallContent toolCall && IsGenerateSandboxedUi(toolCall.Name))
                    {
                        var callId = !string.IsNullOrWhiteSpace(toolCall.CallId)
                            ? toolCall.CallId
                            : $"iui-{Guid.NewGuid().ToString("N")[..12]}";

                        if (activeCalls.TryGetValue(callId, out var activeCall))
                        {
                            if (!activeCall.Completed)
                            {
                                CompleteStreamCall(activeCall, emittedContents);
                            }

                            FinalizeStreamedPayload(activeCall, emittedContents);
                            continue;
                        }

                        // Buffered fallback path.
                        var bufferedPayload = IntelligentUiPayload.FromArguments(toolCall.Arguments);
                        IReadOnlyList<IntelligentUiValidationIssue> issues = [];
                        if (_options.ValidateOutput)
                        {
                            issues = IntelligentUiValidator.Validate(bufferedPayload);
                            IntelligentUiDiagnostics.RecordValidationIssues(issues);
                            LogValidationIssues(callId, issues);
                            if (attempt < maxAttempts)
                            {
                                var errors = issues.Where(static i => i.Severity == IntelligentUiValidationSeverity.Error).ToList();
                                if (errors.Count > 0)
                                {
                                    retryFeedback =
                                        "Your previous generateSandboxedUi call violated sandbox constraints:\n- " +
                                        string.Join("\n- ", errors.Select(static e => $"{e.Code}: {e.Message}")) +
                                        "\nPlease call generateSandboxedUi again fixing these issues.";
                                    continue;
                                }
                            }
                        }

                        if (issues.Count > 0)
                        {
                            emittedContents.Add(new IntelligentUiValidationContent(callId, issues));
                        }

                        foreach (var d in ExpandBufferedPayload(callId, bufferedPayload))
                        {
                            emittedContents.Add(new IntelligentUiDeltaContent(d));
                        }

                        IntelligentUiDiagnostics.RecordWidgetGeneration(
                            wasStreamed: false,
                            succeeded: !issues.Any(static i => i.Severity == IntelligentUiValidationSeverity.Error),
                            widgetStopwatch.Elapsed.TotalMilliseconds);
                        emittedContents.Add(new IntelligentUiPayloadContent(
                            callId,
                            bufferedPayload,
                            wasStreamed: false,
                            rawArgumentsJson: SerializeArgumentsJson(bufferedPayload)));
                        continue;
                    }

                    emittedContents.Add(content);
                }

                if (emittedContents.Count > 0)
                {
                    yield return new ChatResponseUpdate
                    {
                        Role = update.Role ?? ChatRole.Assistant,
                        ResponseId = update.ResponseId,
                        MessageId = update.MessageId,
                        ModelId = update.ModelId,
                        CreatedAt = update.CreatedAt,
                        FinishReason = update.FinishReason,
                        Contents = emittedContents,
                    };
                }
            }

            // Finalize any streamed calls that didn't receive a matching FunctionCallContent.
            var trailingContents = new List<AIContent>();
            foreach (var activeCall in activeCalls.Values)
            {
                if (!activeCall.Completed)
                {
                    CompleteStreamCall(activeCall, trailingContents);
                }

                FinalizeStreamedPayload(activeCall, trailingContents);
            }

            if (trailingContents.Count > 0)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, trailingContents);
            }

            if (retryFeedback is not null && attempt < maxAttempts)
            {
                IntelligentUiDiagnostics.WidgetRetries.Add(1);
                IntelligentUiDiagnostics.ValidationRetrying(_logger, attempt, retryFeedback);
                conversation.Add(new ChatMessage(ChatRole.User, retryFeedback));
                continue;
            }

            yield break;
        }
    }

    /// <summary>Serializes <paramref name="payload"/> into a canonical JSON arguments string.</summary>
    public static string SerializeArgumentsJson(IntelligentUiPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var obj = new JsonObject();
        if (payload.InitialHeight is { } height && double.IsFinite(height))
        {
            obj["initialHeight"] = height;
        }

        if (payload.PlaceholderMessages is { Count: > 0 } placeholders)
        {
            var arr = new JsonArray();
            foreach (var p in placeholders) arr.Add((JsonNode?)JsonValue.Create(p));
            obj["placeholderMessages"] = arr;
        }

        if (payload.Css is not null) obj["css"] = payload.Css;
        if (payload.Html is not null) obj["html"] = payload.Html;
        if (payload.JsFunctions is not null) obj["jsFunctions"] = payload.JsFunctions;

        if (payload.JsExpressions is { Count: > 0 } expressions)
        {
            var arr = new JsonArray();
            foreach (var e in expressions) arr.Add((JsonNode?)JsonValue.Create(e));
            obj["jsExpressions"] = arr;
        }

        return obj.ToJsonString();
    }

    private ChatOptions PrepareChatOptions(ChatOptions? options)
    {
        var effective = options?.Clone() ?? new ChatOptions();
        if (!_options.InjectToolDeclaration)
        {
            return effective;
        }

        effective.Tools ??= [];
        var hasTool = effective.Tools.Any(static t => IsGenerateSandboxedUi(t.Name));
        if (!hasTool)
        {
            effective.Tools.Add(DefaultToolDeclaration);
        }

        return effective;
    }

    private void CompleteStreamCall(ActiveCall activeCall, List<AIContent> emittedContents)
    {
        activeCall.Completed = true;
        foreach (var finalDelta in activeCall.Parser.Complete())
        {
            emittedContents.Add(new IntelligentUiDeltaContent(finalDelta));
        }
    }

    private void FinalizeStreamedPayload(ActiveCall activeCall, List<AIContent> emittedContents)
    {
        if (activeCall.PayloadEmitted)
        {
            return;
        }

        activeCall.PayloadEmitted = true;
        var payload = activeCall.Parser.BuildPayloadSnapshot();
        var hasErrors = EmitValidationIfEnabled(activeCall.CallId, payload, emittedContents);
        IntelligentUiDiagnostics.RecordWidgetGeneration(
            wasStreamed: true,
            succeeded: !hasErrors,
            activeCall.Stopwatch.Elapsed.TotalMilliseconds);
        emittedContents.Add(new IntelligentUiPayloadContent(activeCall.CallId, payload, wasStreamed: true));
    }

    private bool EmitValidationIfEnabled(
        string callId,
        IntelligentUiPayload payload,
        List<AIContent> emittedContents)
    {
        if (!_options.ValidateOutput)
        {
            return false;
        }

        var issues = IntelligentUiValidator.Validate(payload);
        IntelligentUiDiagnostics.RecordValidationIssues(issues);
        LogValidationIssues(callId, issues);
        if (issues.Count > 0)
        {
            emittedContents.Add(new IntelligentUiValidationContent(callId, issues));
        }

        return issues.Any(static i => i.Severity == IntelligentUiValidationSeverity.Error);
    }

    private void LogValidationIssues(string callId, IReadOnlyList<IntelligentUiValidationIssue> issues)
    {
        foreach (var issue in issues)
        {
            if (issue.Severity == IntelligentUiValidationSeverity.Error)
            {
                IntelligentUiDiagnostics.ValidationError(_logger, callId, issue.Code, issue.Message);
            }
            else
            {
                IntelligentUiDiagnostics.ValidationWarning(_logger, callId, issue.Code, issue.Message);
            }
        }
    }

    private static IEnumerable<IntelligentUiDelta> ExpandBufferedPayload(
        string toolCallId,
        IntelligentUiPayload payload)
    {
        var messageId = IntelligentUiConstants.FormatActivityMessageId(toolCallId);
        yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.Snapshot, InitialHeight: payload.InitialHeight, Generating: true);

        if (payload.PlaceholderMessages is { Count: > 0 } placeholders)
        {
            yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AddProperty, "placeholderMessages", new JsonArray());
            foreach (var msg in placeholders)
            {
                yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AppendArrayItem, "placeholderMessages", ArrayItem: msg);
            }
        }

        if (payload.Css is not null)
        {
            yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AddProperty, "css", JsonValue.Create(payload.Css)!);
            yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AddProperty, "cssComplete", JsonValue.Create(true)!);
        }

        if (payload.Html is not null)
        {
            if (payload.Html.Length > 0)
            {
                yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AddProperty, "html", new JsonArray());
                yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AppendArrayItem, "html", ArrayItem: payload.Html);
            }

            yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AddProperty, "htmlComplete", JsonValue.Create(true)!);
        }

        if (payload.JsFunctions is not null)
        {
            yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AddProperty, "jsFunctions", JsonValue.Create(payload.JsFunctions)!);
            yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AddProperty, "jsFunctionsComplete", JsonValue.Create(true)!);
        }

        if (payload.JsExpressions is { Count: > 0 } expressions)
        {
            yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AddProperty, "jsExpressions", new JsonArray());
            foreach (var expr in expressions)
            {
                yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AppendArrayItem, "jsExpressions", ArrayItem: expr);
            }

            yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.AddProperty, "jsExpressionsComplete", JsonValue.Create(true)!);
        }

        yield return new IntelligentUiDelta(toolCallId, messageId, IntelligentUiDeltaKind.Complete, Generating: false);
    }

    private static bool IsGenerateSandboxedUi(string? toolName) =>
        string.Equals(toolName, IntelligentUiConstants.ToolName, StringComparison.Ordinal);

    private sealed class ActiveCall(string callId)
    {
        public string CallId { get; } = callId;
        public IntelligentUiArgsParser Parser { get; } = new(callId);
        public Stopwatch Stopwatch { get; } = Stopwatch.StartNew();
        public bool Completed { get; set; }
        public bool PayloadEmitted { get; set; }
    }
}
