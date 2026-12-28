using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Reusable Microsoft Agent Framework <see cref="AIAgent"/> hosted via <c>MapAGUIServer</c> that implements
/// the Intelligent UI streaming protocol (wire activity type <c>open-generative-ui</c>) natively in .NET.
/// Streams live <c>generateSandboxedUi</c> tool-call argument deltas through <see cref="IntelligentUiArgsParser"/>
/// when available (including OpenAI Chat Completions and Responses API via <see cref="OpenAiToolArgsDeltaExtractor"/>),
/// and automatically falls back to buffered <see cref="FunctionCallContent"/> emission otherwise.
/// </summary>
public class IntelligentUiWidgetAguiAgent : DelegatingAIAgent
{
    private static readonly IntelligentUiToolDeclaration DefaultToolDeclaration = new();

    private readonly IChatClient _chatClient;
    private readonly IntelligentUiWidgetAguiAgentOptions _options;
    private readonly ActiveRunRegistry _runRegistry;
    private readonly ILogger _logger;

    /// <summary>Initializes a new <see cref="IntelligentUiWidgetAguiAgent"/> wrapping <paramref name="chatClient"/>.</summary>
    public IntelligentUiWidgetAguiAgent(
        IChatClient chatClient,
        IntelligentUiWidgetAguiAgentOptions options,
        ActiveRunRegistry runRegistry,
        ILoggerFactory? loggerFactory = null)
        : base(CreateInnerAgent(chatClient, options))
    {
        ArgumentNullException.ThrowIfNull(runRegistry);

        _chatClient = chatClient;
        _options = options;
        _runRegistry = runRegistry;
        _logger = loggerFactory is not null
            ? loggerFactory.CreateLogger(GetType())
            : NullLogger.Instance;
    }

    /// <inheritdoc />
    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var updates = new List<AgentResponseUpdate>();
        await foreach (var update in RunCoreStreamingAsync(messages, session, options, cancellationToken)
            .ConfigureAwait(false))
        {
            updates.Add(update);
        }

        return updates.ToAgentResponse();
    }

    /// <inheritdoc />
    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var (runInput, threadId, runId) = ResolveRunIdentity(options);
        using var runRegistration = _runRegistry.Register(threadId, runId, cancellationToken);
        var ct = runRegistration.Token;

        var historyMessages = messages.ToList();
        var routingDecision = ResolveRoutingDecision(options);
        var conversation = BuildConversation(runInput, historyMessages, routingDecision);
        var chatOptions = BuildChatOptions(runInput);

        _logger.LogInformation(
            "Starting Open Intelligent UI AG-UI run: thread={ThreadId}, run={RunId}",
            threadId,
            runId);

        var maxAttempts = 1 + _options.MaxValidationRetries;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var runState = new StreamingRunState(
                _options.ToolArgsDeltaExtractorFactory?.Invoke(),
                _options.EmitToolCallEvents,
                _options.EmitReasoningUpdates);

            var retryFeedback = (string?)null;
            var streamEnumerator = _chatClient
                .GetStreamingResponseAsync(conversation, chatOptions, ct)
                .GetAsyncEnumerator(ct);

            try
            {
                while (true)
                {
                    bool hasNext;
                    try
                    {
                        hasNext = await streamEnumerator.MoveNextAsync().ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        _logger.LogInformation(
                            "Cancelled Open Intelligent UI AG-UI run: thread={ThreadId}, run={RunId}",
                            threadId,
                            runId);
                        yield break;
                    }

                    if (!hasNext)
                    {
                        break;
                    }

                    var update = streamEnumerator.Current;

                    // 1. Extract incremental tool-call argument deltas (OpenAI Chat/Responses or custom AIContent).
                    foreach (var delta in ExtractDeltas(update, runState))
                    {
                        foreach (var ev in ProcessToolArgsDelta(delta, runState))
                        {
                            yield return ev;
                        }
                    }

                    // 2. Process standard MEAI AIContent items.
                    foreach (var content in update.Contents)
                    {
                        switch (content)
                        {
                            case TextReasoningContent reasoning:
                                runState.ActiveTextMessageId = null;
                                foreach (var ev in ProcessReasoningContent(reasoning, runState))
                                {
                                    yield return ev;
                                }
                                break;

                            case TextContent textContent when !string.IsNullOrEmpty(textContent.Text):
                                foreach (var ev in CloseActiveReasoning(runState))
                                {
                                    yield return ev;
                                }

                                runState.ActiveTextMessageId ??= $"msg-{Guid.NewGuid().ToString("N")[..16]}";
                                yield return A2uiSurfaceEmitter.Text(textContent.Text, runState.ActiveTextMessageId);
                                break;

                            case FunctionCallContent toolCall when IsGenerateSandboxedUi(toolCall.Name):
                                runState.ActiveTextMessageId = null;
                                foreach (var ev in CloseActiveReasoning(runState))
                                {
                                    yield return ev;
                                }

                                var bufferedResult = ProcessCompletedToolCall(toolCall, runState, attempt < maxAttempts);
                                if (bufferedResult.RetryFeedback is not null)
                                {
                                    retryFeedback = bufferedResult.RetryFeedback;
                                }
                                else
                                {
                                    foreach (var ev in bufferedResult.Updates)
                                    {
                                        yield return ev;
                                    }
                                }
                                break;
                        }
                    }
                }
            }
            finally
            {
                await streamEnumerator.DisposeAsync().ConfigureAwait(false);
            }

            if (ct.IsCancellationRequested)
            {
                yield break;
            }

            // Finalize any streamed parsers that did not receive a matching FunctionCallContent.
            foreach (var ev in FinalizeRemainingStreams(runState))
            {
                yield return ev;
            }

            foreach (var ev in CloseActiveReasoning(runState))
            {
                yield return ev;
            }

            if (retryFeedback is not null && attempt < maxAttempts)
            {
                _logger.LogWarning(
                    "Open Intelligent UI buffered validation failed on attempt {Attempt}; retrying: {Reason}",
                    attempt,
                    retryFeedback);
                conversation.Add(new ChatMessage(ChatRole.User, retryFeedback));
                continue;
            }

            _logger.LogInformation(
                "Completed Open Intelligent UI AG-UI run: thread={ThreadId}, run={RunId}, streamedCalls={StreamedCalls}, bufferedCalls={BufferedCalls}, totalMs={TotalMs}",
                threadId,
                runId,
                runState.StreamedCallCount,
                runState.BufferedCallCount,
                stopwatch.ElapsedMilliseconds);
            yield break;
        }
    }

    private List<ChatMessage> BuildConversation(
        RunAgentInput? runInput,
        IReadOnlyList<ChatMessage> fallbackMessages,
        PresentationDecision? routingDecision)
    {
        var clientContext = AguiConversationInspector.ExtractContextEntries(runInput);
        var basePrompt = _options.SystemPrompt;
        if (routingDecision is not null)
        {
            var hint = $"Selected presentation for this turn: visualization={routingDecision.VisualizationKind}.";
            if (!string.IsNullOrWhiteSpace(routingDecision.Guidance))
            {
                hint = $"{hint} {routingDecision.Guidance}";
            }

            basePrompt = string.IsNullOrWhiteSpace(basePrompt)
                ? $"{IntelligentUiPrompts.DefaultSystemPrompt}\n\n{hint}"
                : $"{basePrompt.Trim()}\n\n{hint}";
        }

        var instructions = IntelligentUiPrompts.BuildSystemInstructions(
            basePrompt,
            _options.DefaultDesignSkill,
            clientContext);

        var conversation = new List<ChatMessage>
        {
            new(ChatRole.System, instructions),
        };

        var summary = AguiConversationInspector.BuildConversationSummary(
            runInput,
            fallbackMessages,
            A2uiSurfaceEnvelopeOptions.DefaultActivityType,
            _options.MaxHistoryMessages,
            _options.MaxPromptChars);
        var latestUser = AguiConversationInspector.ExtractLatestUserText(
            runInput,
            fallbackMessages,
            _options.MaxPromptChars);

        if (!string.IsNullOrWhiteSpace(summary) &&
            !string.Equals(summary.Trim(), $"user: {latestUser.Trim()}", StringComparison.Ordinal))
        {
            conversation.Add(new ChatMessage(
                ChatRole.System,
                $"Recent conversation context (earlier widgets are immutable snapshots; follow-ups generate a fresh widget when needed):\n{summary}"));
        }

        conversation.Add(new ChatMessage(
            ChatRole.User,
            string.IsNullOrWhiteSpace(latestUser) ? "Create an interactive visualization." : latestUser));

        return conversation;
    }

    private ChatOptions BuildChatOptions(RunAgentInput? runInput)
    {
        var chatOptions = new ChatOptions
        {
            Tools = [],
        };

        // Honor frontend-supplied generateSandboxedUi tool schema if present in RunAgentInput.Tools,
        // otherwise attach the canonical declaration-only tool so FunctionInvokingChatClient never intercepts it.
        var hasGenerateTool = false;
        if (runInput?.Tools is { Count: > 0 } clientTools)
        {
            foreach (var tool in clientTools)
            {
                if (tool is null || string.IsNullOrWhiteSpace(tool.Name))
                {
                    continue;
                }

                if (IsGenerateSandboxedUi(tool.Name))
                {
                    hasGenerateTool = true;
                    chatOptions.Tools.Add(new IntelligentUiToolDeclaration(
                        description: string.IsNullOrWhiteSpace(tool.Description) ? null : tool.Description,
                        jsonSchema: tool.Parameters is { ValueKind: JsonValueKind.Object } parameters ? parameters : null,
                        name: tool.Name));
                }
            }
        }

        if (!hasGenerateTool)
        {
            chatOptions.Tools.Add(DefaultToolDeclaration);
        }

        _options.ConfigureChatOptions?.Invoke(runInput, chatOptions);
        return chatOptions;
    }

    private static IEnumerable<IntelligentUiToolArgsDeltaContent> ExtractDeltas(
        ChatResponseUpdate update,
        StreamingRunState state)
    {
        foreach (var content in update.Contents)
        {
            if (content is IntelligentUiToolArgsDeltaContent directDelta)
            {
                yield return directDelta;
            }
        }

        if (state.DeltaExtractor is not null)
        {
            foreach (var extracted in state.DeltaExtractor.Extract(update))
            {
                yield return extracted;
            }
        }
    }

    private static IEnumerable<AgentResponseUpdate> ProcessToolArgsDelta(
        IntelligentUiToolArgsDeltaContent delta,
        StreamingRunState state)
    {
        if (!string.IsNullOrEmpty(delta.ToolName))
        {
            state.KnownToolNames[delta.CallId] = delta.ToolName;
        }

        if (!state.KnownToolNames.TryGetValue(delta.CallId, out var toolName) ||
            !IsGenerateSandboxedUi(toolName))
        {
            yield break;
        }

        foreach (var ev in CloseActiveReasoning(state))
        {
            yield return ev;
        }

        if (!state.ActiveCalls.TryGetValue(delta.CallId, out var activeCall))
        {
            activeCall = new ActiveStreamCall(delta.CallId);
            state.ActiveCalls[delta.CallId] = activeCall;
            state.StreamedCallCount++;

            if (state.EmitToolCallEvents)
            {
                activeCall.HeldToolEvents.Add(IntelligentUiSurfaceEmitter.ToolCallStart(delta.CallId, toolName));
            }
        }

        if (!string.IsNullOrEmpty(delta.ArgumentsDelta))
        {
            var activityEvents = activeCall.Parser.Write(delta.ArgumentsDelta);

            if (state.EmitToolCallEvents)
            {
                var argsEvent = IntelligentUiSurfaceEmitter.ToolCallArgs(delta.CallId, delta.ArgumentsDelta);
                if (!activeCall.ToolEventsFlushed)
                {
                    activeCall.HeldToolEvents.Add(argsEvent);
                }
                else
                {
                    yield return argsEvent;
                }
            }

            foreach (var actEv in activityEvents)
            {
                yield return actEv;

                if (state.EmitToolCallEvents && !activeCall.ToolEventsFlushed)
                {
                    activeCall.ToolEventsFlushed = true;
                    foreach (var held in activeCall.HeldToolEvents)
                    {
                        yield return held;
                    }

                    activeCall.HeldToolEvents.Clear();
                }
            }
        }

        if (delta.IsCompleted && !activeCall.Completed)
        {
            foreach (var ev in CompleteStreamCall(activeCall, state.EmitToolCallEvents))
            {
                yield return ev;
            }
        }
    }

    private (IReadOnlyList<AgentResponseUpdate> Updates, string? RetryFeedback) ProcessCompletedToolCall(
        FunctionCallContent toolCall,
        StreamingRunState state,
        bool canRetry)
    {
        var callId = !string.IsNullOrWhiteSpace(toolCall.CallId)
            ? toolCall.CallId
            : $"iui-{Guid.NewGuid().ToString("N")[..12]}";

        // If this tool call was already progressively streamed, finalize it once and validate for diagnostics.
        if (state.ActiveCalls.TryGetValue(callId, out var activeCall))
        {
            var updates = new List<AgentResponseUpdate>();
            if (!activeCall.Completed)
            {
                updates.AddRange(CompleteStreamCall(activeCall, state.EmitToolCallEvents));
            }

            if (_options.ValidateOutput)
            {
                var payload = activeCall.Parser.BuildPayloadSnapshot();
                LogValidationIssues(callId, IntelligentUiValidator.Validate(payload));
            }

            return (updates, null);
        }

        // Buffered fallback path: provider only materialized FunctionCallContent at tool completion.
        state.BufferedCallCount++;
        var bufferedPayload = IntelligentUiPayload.FromArguments(toolCall.Arguments);

        if (_options.ValidateOutput)
        {
            var issues = IntelligentUiValidator.Validate(bufferedPayload);
            LogValidationIssues(callId, issues);

            if (canRetry)
            {
                var errors = issues.Where(i => i.Severity == IntelligentUiValidationSeverity.Error).ToList();
                if (errors.Count > 0)
                {
                    var feedback =
                        "Your previous generateSandboxedUi call violated sandbox constraints:\n- " +
                        string.Join("\n- ", errors.Select(e => $"{e.Code}: {e.Message}")) +
                        "\nPlease call generateSandboxedUi again fixing these issues.";
                    return ([], feedback);
                }
            }
        }

        var rawArgsJson = state.EmitToolCallEvents ? SerializeArgumentsJson(bufferedPayload) : null;
        var emitted = IntelligentUiSurfaceEmitter
            .EmitPayload(callId, bufferedPayload, state.EmitToolCallEvents, rawArgsJson)
            .ToList();

        return (emitted, null);
    }

    private IEnumerable<AgentResponseUpdate> FinalizeRemainingStreams(StreamingRunState state)
    {
        foreach (var activeCall in state.ActiveCalls.Values)
        {
            if (activeCall.Completed)
            {
                continue;
            }

            foreach (var ev in CompleteStreamCall(activeCall, state.EmitToolCallEvents))
            {
                yield return ev;
            }

            if (_options.ValidateOutput)
            {
                LogValidationIssues(activeCall.CallId, IntelligentUiValidator.Validate(activeCall.Parser.BuildPayloadSnapshot()));
            }
        }
    }

    private static IEnumerable<AgentResponseUpdate> CompleteStreamCall(
        ActiveStreamCall activeCall,
        bool emitToolCallEvents)
    {
        activeCall.Completed = true;

        foreach (var ev in activeCall.Parser.Complete())
        {
            yield return ev;
        }

        if (!emitToolCallEvents)
        {
            yield break;
        }

        if (!activeCall.ToolEventsFlushed)
        {
            activeCall.ToolEventsFlushed = true;
            foreach (var held in activeCall.HeldToolEvents)
            {
                yield return held;
            }

            activeCall.HeldToolEvents.Clear();
        }

        yield return IntelligentUiSurfaceEmitter.ToolCallEnd(activeCall.CallId);
    }

    private void LogValidationIssues(string callId, IReadOnlyList<IntelligentUiValidationIssue> issues)
    {
        foreach (var issue in issues)
        {
            if (issue.Severity == IntelligentUiValidationSeverity.Error)
            {
                _logger.LogWarning(
                    "Intelligent UI validation error on call {CallId} ({Code}): {Message}",
                    callId,
                    issue.Code,
                    issue.Message);
            }
            else
            {
                _logger.LogDebug(
                    "Intelligent UI validation warning on call {CallId} ({Code}): {Message}",
                    callId,
                    issue.Code,
                    issue.Message);
            }
        }
    }

    private static string SerializeArgumentsJson(IntelligentUiPayload payload)
    {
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

    private static IEnumerable<AgentResponseUpdate> ProcessReasoningContent(
        TextReasoningContent reasoning,
        StreamingRunState state)
    {
        if (!state.EmitReasoningUpdates)
        {
            yield break;
        }

        var hasText = !string.IsNullOrEmpty(reasoning.Text);
        var hasProtected = !string.IsNullOrEmpty(reasoning.ProtectedData);
        if (!hasText && !hasProtected)
        {
            yield break;
        }

        if (state.ActiveReasoningMessageId is null)
        {
            var messageId = $"reason-{Guid.NewGuid().ToString("N")[..12]}";
            state.ActiveReasoningMessageId = messageId;
            yield return A2uiSurfaceEmitter.ReasoningStart(messageId);
            yield return A2uiSurfaceEmitter.ReasoningMessageStart(messageId);
        }

        var activeId = state.ActiveReasoningMessageId;
        if (hasText)
        {
            yield return A2uiSurfaceEmitter.ReasoningMessageContent(activeId, reasoning.Text!);
        }

        if (hasProtected)
        {
            yield return A2uiSurfaceEmitter.ReasoningEncryptedValue(activeId, reasoning.ProtectedData!);
        }
    }

    private static IEnumerable<AgentResponseUpdate> CloseActiveReasoning(StreamingRunState state)
    {
        if (state.ActiveReasoningMessageId is not { } messageId)
        {
            yield break;
        }

        state.ActiveReasoningMessageId = null;
        yield return A2uiSurfaceEmitter.ReasoningMessageEnd(messageId);
        yield return A2uiSurfaceEmitter.ReasoningEnd(messageId);
    }

    private static bool IsGenerateSandboxedUi(string? toolName) =>
        string.Equals(toolName, IntelligentUiConstants.ToolName, StringComparison.Ordinal);

    private static PresentationDecision? ResolveRoutingDecision(AgentRunOptions? options)
    {
        if (options is ChatClientAgentRunOptions { ChatOptions.AdditionalProperties: { } props } &&
            props.TryGetValue(IntelligentUiConstants.RoutingDecisionPropertyKey, out var value) &&
            value is PresentationDecision decision)
        {
            return decision;
        }

        return null;
    }

    private static (RunAgentInput? RunInput, string ThreadId, string RunId) ResolveRunIdentity(AgentRunOptions? options)
    {
        RunAgentInput? runInput = null;
        if (options is ChatClientAgentRunOptions { ChatOptions: { } runChatOptions })
        {
            runChatOptions.TryGetRunAgentInput(out runInput);
        }

        var threadId = runInput?.ThreadId ?? Guid.NewGuid().ToString("N");
        var runId = runInput?.RunId ?? Guid.NewGuid().ToString("N");
        return (runInput, threadId, runId);
    }

    private static AIAgent CreateInnerAgent(IChatClient chatClient, IntelligentUiWidgetAguiAgentOptions options)
    {
        ArgumentNullException.ThrowIfNull(chatClient);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        return new ChatClientAgent(chatClient, name: options.Name, description: options.Description);
    }

    private sealed class ActiveStreamCall
    {
        public ActiveStreamCall(string callId)
        {
            CallId = callId;
            Parser = new IntelligentUiArgsParser(callId);
        }

        public string CallId { get; }
        public IntelligentUiArgsParser Parser { get; }
        public List<AgentResponseUpdate> HeldToolEvents { get; } = [];
        public bool ToolEventsFlushed { get; set; }
        public bool Completed { get; set; }
    }

    private sealed class StreamingRunState
    {
        public StreamingRunState(
            IIntelligentUiToolArgsDeltaExtractor? deltaExtractor,
            bool emitToolCallEvents,
            bool emitReasoningUpdates)
        {
            DeltaExtractor = deltaExtractor;
            EmitToolCallEvents = emitToolCallEvents;
            EmitReasoningUpdates = emitReasoningUpdates;
        }

        public IIntelligentUiToolArgsDeltaExtractor? DeltaExtractor { get; }
        public bool EmitToolCallEvents { get; }
        public bool EmitReasoningUpdates { get; }
        public Dictionary<string, string> KnownToolNames { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, ActiveStreamCall> ActiveCalls { get; } = new(StringComparer.Ordinal);
        public string? ActiveReasoningMessageId { get; set; }
        public string? ActiveTextMessageId { get; set; }
        public int StreamedCallCount { get; set; }
        public int BufferedCallCount { get; set; }
    }
}
