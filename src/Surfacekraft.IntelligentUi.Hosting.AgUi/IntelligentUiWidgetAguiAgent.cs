using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// Reusable Microsoft Agent Framework <see cref="AIAgent"/> hosted via <c>MapAGUIServer</c> that implements
/// the Intelligent UI streaming protocol (wire activity type <c>open-generative-ui</c>) natively in .NET,
/// built cleanly on top of <see cref="IntelligentUiChatClient"/>.
/// </summary>
public class IntelligentUiWidgetAguiAgent : DelegatingAIAgent
{
    private static readonly IntelligentUiToolDeclaration DefaultToolDeclaration = new();

    private readonly IChatClient _intelligentUiChatClient;
    private readonly IntelligentUiWidgetAguiAgentOptions _options;
    private readonly ActiveRunRegistry _runRegistry;
    private readonly ILogger _logger;

    /// <summary>Initializes a new <see cref="IntelligentUiWidgetAguiAgent"/> wrapping <paramref name="chatClient"/>.</summary>
    public IntelligentUiWidgetAguiAgent(
        IChatClient chatClient,
        IntelligentUiWidgetAguiAgentOptions options,
        ActiveRunRegistry runRegistry,
        ILoggerFactory? loggerFactory = null,
        IEnumerable<IToolArgsDeltaExtractorFactory>? extractorFactories = null)
        : this(
            EnsureIntelligentUiChatClient(chatClient, options, loggerFactory, extractorFactories),
            options,
            runRegistry,
            loggerFactory,
            validated: true)
    {
    }

    private IntelligentUiWidgetAguiAgent(
        IChatClient intelligentUiChatClient,
        IntelligentUiWidgetAguiAgentOptions options,
        ActiveRunRegistry runRegistry,
        ILoggerFactory? loggerFactory,
        bool validated)
        : base(new ChatClientAgent(intelligentUiChatClient, name: options.Name, description: options.Description))
    {
        ArgumentNullException.ThrowIfNull(runRegistry);
        _ = validated;

        _intelligentUiChatClient = intelligentUiChatClient;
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
        var conversation = BuildConversation(runInput, historyMessages, routingDecision, AguiConversationInspector.ExtractExtraContext(options));
        var chatOptions = BuildChatOptions(runInput);

        _logger.LogInformation(
            "Starting Open Intelligent UI AG-UI run: thread={ThreadId}, run={RunId}",
            threadId,
            runId);

        var observer = _options.RunObserverFactory?.Invoke(runInput);
        var runState = new RunBridgeState(_options.EmitToolCallEvents, _options.EmitReasoningUpdates, threadId, runId, stopwatch, observer);
        var streamEnumerator = _intelligentUiChatClient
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

                foreach (var content in streamEnumerator.Current.Contents)
                {
                    foreach (var ev in TranslateContent(content, runState))
                    {
                        yield return ev;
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

        foreach (var ev in FlushIncompleteToolCalls(runState))
        {
            yield return ev;
        }

        foreach (var ev in CloseActiveReasoning(runState))
        {
            yield return ev;
        }

        _logger.LogInformation(
            "Completed Open Intelligent UI AG-UI run: thread={ThreadId}, run={RunId}, streamedCalls={StreamedCalls}, bufferedCalls={BufferedCalls}, totalMs={TotalMs}",
            threadId,
            runId,
            runState.StreamedCallCount,
            runState.BufferedCallCount,
            stopwatch.ElapsedMilliseconds);
    }

    private IEnumerable<AgentResponseUpdate> TranslateContent(AIContent content, RunBridgeState state)
    {
        switch (content)
        {
            case TextReasoningContent reasoning:
                foreach (var ev in ProcessReasoningContent(reasoning, state))
                {
                    yield return ev;
                }
                yield break;

            case TextContent textContent when !string.IsNullOrEmpty(textContent.Text):
                foreach (var ev in CloseActiveReasoning(state))
                {
                    yield return ev;
                }

                yield return A2uiSurfaceEmitter.Text(textContent.Text);
                yield break;

            case ToolArgsDeltaContent rawDelta when IsGenerateSandboxedUi(rawDelta.ToolName):
                foreach (var ev in CloseActiveReasoning(state))
                {
                    yield return ev;
                }

                if (!state.EmitToolCallEvents)
                {
                    yield break;
                }

                var tracked = state.GetOrAddCall(rawDelta.CallId);
                if (!tracked.StartRecorded)
                {
                    tracked.StartRecorded = true;
                    var startEv = IntelligentUiSurfaceEmitter.ToolCallStart(rawDelta.CallId, rawDelta.ToolName!);
                    if (tracked.ToolEventsFlushed) yield return startEv;
                    else tracked.HeldToolEvents.Add(startEv);
                }

                if (!string.IsNullOrEmpty(rawDelta.ArgumentsDelta))
                {
                    var argsEv = IntelligentUiSurfaceEmitter.ToolCallArgs(rawDelta.CallId, rawDelta.ArgumentsDelta);
                    if (tracked.ToolEventsFlushed) yield return argsEv;
                    else tracked.HeldToolEvents.Add(argsEv);
                }
                yield break;

            case IntelligentUiDeltaContent deltaContent:
                foreach (var ev in CloseActiveReasoning(state))
                {
                    yield return ev;
                }

                yield return IntelligentUiSurfaceEmitter.FromDelta(
                    deltaContent.Delta,
                    _options.CspOptions,
                    _options.HostFunctions,
                    _options.SandboxEndpointPrefix);

                if (state.EmitToolCallEvents)
                {
                    var call = state.GetOrAddCall(deltaContent.Delta.ToolCallId);
                    if (!call.ToolEventsFlushed)
                    {
                        call.ToolEventsFlushed = true;
                        if (!call.StartRecorded)
                        {
                            call.StartRecorded = true;
                            yield return IntelligentUiSurfaceEmitter.ToolCallStart(deltaContent.Delta.ToolCallId);
                        }

                        foreach (var held in call.HeldToolEvents)
                        {
                            yield return held;
                        }

                        call.HeldToolEvents.Clear();
                    }

                    if (deltaContent.Delta.Kind == IntelligentUiDeltaKind.Complete && !call.EndEmitted)
                    {
                        call.EndEmitted = true;
                        call.EndPendingPayload = true;
                    }
                }
                yield break;

            case IntelligentUiValidationContent validationContent:
                if (state.Observer is not null)
                {
                    foreach (var ev in state.Observer.OnWidgetValidation(
                        state.ThreadId,
                        state.RunId,
                        validationContent.ToolCallId,
                        validationContent.Issues))
                    {
                        yield return ev;
                    }
                }
                yield break;

            case IntelligentUiPayloadContent payloadContent:
                if (payloadContent.WasStreamed)
                {
                    state.StreamedCallCount++;
                }
                else
                {
                    state.BufferedCallCount++;
                }

                if (state.Observer is not null)
                {
                    foreach (var ev in state.Observer.OnWidgetCompleted(
                        state.ThreadId,
                        state.RunId,
                        payloadContent,
                        state.Stopwatch.Elapsed))
                    {
                        yield return ev;
                    }
                }

                if (state.EmitToolCallEvents)
                {
                    var call = state.GetOrAddCall(payloadContent.ToolCallId);
                    if (!call.ToolEventsFlushed)
                    {
                        call.ToolEventsFlushed = true;
                        if (!call.StartRecorded)
                        {
                            call.StartRecorded = true;
                            yield return IntelligentUiSurfaceEmitter.ToolCallStart(payloadContent.ToolCallId);
                        }

                        foreach (var held in call.HeldToolEvents)
                        {
                            yield return held;
                        }

                        call.HeldToolEvents.Clear();
                    }

                    if (!payloadContent.WasStreamed && !string.IsNullOrEmpty(payloadContent.RawArgumentsJson))
                    {
                        yield return IntelligentUiSurfaceEmitter.ToolCallArgs(
                            payloadContent.ToolCallId,
                            payloadContent.RawArgumentsJson);
                    }

                    if (!call.EndFlushed)
                    {
                        call.EndEmitted = true;
                        call.EndFlushed = true;
                        yield return IntelligentUiSurfaceEmitter.ToolCallEnd(payloadContent.ToolCallId);
                    }
                }
                yield break;
        }
    }

    private static IEnumerable<AgentResponseUpdate> FlushIncompleteToolCalls(RunBridgeState state)
    {
        if (!state.EmitToolCallEvents)
        {
            yield break;
        }

        foreach (var call in state.Calls.Values)
        {
            if (call.EndFlushed)
            {
                continue;
            }

            if (!call.ToolEventsFlushed)
            {
                call.ToolEventsFlushed = true;
                foreach (var held in call.HeldToolEvents)
                {
                    yield return held;
                }

                call.HeldToolEvents.Clear();
            }

            if (call.StartRecorded || call.EndPendingPayload)
            {
                call.EndFlushed = true;
                yield return IntelligentUiSurfaceEmitter.ToolCallEnd(call.CallId);
            }
        }
    }

    private List<ChatMessage> BuildConversation(
        RunAgentInput? runInput,
        IReadOnlyList<ChatMessage> fallbackMessages,
        PresentationDecision? routingDecision,
        string? extraContext)
    {
        var aguiContext = AguiConversationInspector.ExtractContextEntries(runInput);
        var clientContext = aguiContext
            .Select(static c => new IntelligentUiContextEntry(c.Description, c.Value))
            .ToList();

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
            clientContext,
            _options.HostFunctions);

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

        var runtimeError = ExtractRuntimeError(runInput);
        if (!string.IsNullOrWhiteSpace(extraContext))
        {
            conversation.Add(new ChatMessage(ChatRole.System, extraContext));
        }
        if (runtimeError is not null)
        {
            var repairPrompt = new System.Text.StringBuilder();
            repairPrompt.AppendLine("CLIENT SANDBOX RUNTIME ERROR REPAIR REQUEST:");
            if (!string.IsNullOrWhiteSpace(runtimeError.WidgetMessageId))
            {
                repairPrompt.Append("Failing widget messageId: ").AppendLine(runtimeError.WidgetMessageId);
            }

            repairPrompt.Append("Runtime error: ").AppendLine(runtimeError.ErrorMessage);
            if (!string.IsNullOrWhiteSpace(runtimeError.SourceSnippet))
            {
                repairPrompt.AppendLine("Failing widget snippet:");
                repairPrompt.AppendLine(runtimeError.SourceSnippet);
            }

            repairPrompt.Append("Regenerate the widget cleanly via generateSandboxedUi fixing this exact runtime error without breaking existing functionality.");
            conversation.Add(new ChatMessage(ChatRole.System, repairPrompt.ToString()));
        }

        if (_options.RecallPriorWidgetSourceOnEdit &&
            (runtimeError is not null || AguiConversationInspector.LooksLikeSurfaceEditRequest(latestUser)))
        {
            var priorSource = AguiConversationInspector.ExtractLatestIntelligentUiWidgetSource(
                runInput,
                _options.MaxPriorWidgetSourceChars);
            if (!string.IsNullOrWhiteSpace(priorSource))
            {
                conversation.Add(new ChatMessage(
                    ChatRole.System,
                    $"Prior interactive widget source (for reference during follow-up edits):\n{priorSource}"));
            }
        }

        conversation.Add(new ChatMessage(
            ChatRole.User,
            string.IsNullOrWhiteSpace(latestUser) ? "Create an interactive visualization." : latestUser));

        return conversation;
    }

    internal static IntelligentUiRuntimeError? ExtractRuntimeError(RunAgentInput? runInput)
    {
        if (runInput?.ForwardedProperties is not { ValueKind: JsonValueKind.Object } props ||
            !props.TryGetProperty("intelligentUi", out var iuiProp) ||
            iuiProp.ValueKind != JsonValueKind.Object ||
            !iuiProp.TryGetProperty("runtimeError", out var errProp) ||
            errProp.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!errProp.TryGetProperty("errorMessage", out var msgProp) ||
            msgProp.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(msgProp.GetString()))
        {
            return null;
        }

        var widgetId = errProp.TryGetProperty("widgetMessageId", out var widProp) && widProp.ValueKind == JsonValueKind.String
            ? widProp.GetString()
            : null;
        var snippet = errProp.TryGetProperty("sourceSnippet", out var snipProp) && snipProp.ValueKind == JsonValueKind.String
            ? snipProp.GetString()
            : null;

        return new IntelligentUiRuntimeError(
            ErrorMessage: msgProp.GetString()!.Trim(),
            WidgetMessageId: string.IsNullOrWhiteSpace(widgetId) ? null : widgetId.Trim(),
            SourceSnippet: string.IsNullOrWhiteSpace(snippet) ? null : snippet.Trim());
    }

    private ChatOptions BuildChatOptions(RunAgentInput? runInput)
    {
        var chatOptions = new ChatOptions
        {
            Tools = [],
        };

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

    private static IEnumerable<AgentResponseUpdate> ProcessReasoningContent(
        TextReasoningContent reasoning,
        RunBridgeState state)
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

    private static IEnumerable<AgentResponseUpdate> CloseActiveReasoning(RunBridgeState state)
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

    private static IChatClient EnsureIntelligentUiChatClient(
        IChatClient chatClient,
        IntelligentUiWidgetAguiAgentOptions options,
        ILoggerFactory? loggerFactory,
        IEnumerable<IToolArgsDeltaExtractorFactory>? extractorFactories)
    {
        ArgumentNullException.ThrowIfNull(chatClient);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        if (chatClient.GetService<IntelligentUiChatClient>() is not null)
        {
            return chatClient;
        }

        var middlewareOptions = new IntelligentUiChatClientOptions
        {
            InjectToolDeclaration = true,
            ValidateOutput = options.ValidateOutput,
            MaxValidationRetries = options.MaxValidationRetries,
            RetryOnStreamedValidationError = options.RetryOnStreamedValidationError,
            CspOptions = options.CspOptions,
            LoggerFactory = loggerFactory,
        };
        middlewareOptions.ExtractorFactories.Clear();

        if (options.ToolArgsDeltaExtractorFactory is { } configuredFactory)
        {
            middlewareOptions.ExtractorFactories.Add(new DelegateToolArgsDeltaExtractorFactory(configuredFactory));
        }

        if (extractorFactories is not null)
        {
            foreach (var f in extractorFactories)
            {
                if (f is not null)
                {
                    middlewareOptions.ExtractorFactories.Add(f);
                }
            }
        }

        return new IntelligentUiChatClient(chatClient, middlewareOptions, loggerFactory);
    }

    private sealed class TrackedCall(string callId)
    {
        public string CallId { get; } = callId;
        public List<AgentResponseUpdate> HeldToolEvents { get; } = [];
        public bool StartRecorded { get; set; }
        public bool ToolEventsFlushed { get; set; }
        public bool EndEmitted { get; set; }
        public bool EndPendingPayload { get; set; }
        public bool EndFlushed { get; set; }
    }

    private sealed class RunBridgeState(
        bool emitToolCallEvents,
        bool emitReasoningUpdates,
        string threadId,
        string runId,
        Stopwatch stopwatch,
        IIntelligentUiRunObserver? observer)
    {
        public bool EmitToolCallEvents { get; } = emitToolCallEvents;
        public bool EmitReasoningUpdates { get; } = emitReasoningUpdates;
        public string ThreadId { get; } = threadId;
        public string RunId { get; } = runId;
        public Stopwatch Stopwatch { get; } = stopwatch;
        public IIntelligentUiRunObserver? Observer { get; } = observer;
        public Dictionary<string, TrackedCall> Calls { get; } = new(StringComparer.Ordinal);
        public string? ActiveReasoningMessageId { get; set; }
        public int StreamedCallCount { get; set; }
        public int BufferedCallCount { get; set; }

        public TrackedCall GetOrAddCall(string callId)
        {
            if (!Calls.TryGetValue(callId, out var call))
            {
                call = new TrackedCall(callId);
                Calls[callId] = call;
            }

            return call;
        }
    }
}
