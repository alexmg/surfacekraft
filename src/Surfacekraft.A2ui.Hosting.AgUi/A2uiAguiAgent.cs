using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.Extensions.AI;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Reusable Microsoft Agent Framework <see cref="AIAgent"/> hosted via <c>MapAGUIServer</c> that
/// composes <see cref="A2uiChatClient"/> with progressive AG-UI <c>ACTIVITY_SNAPSHOT</c> /
/// <c>ACTIVITY_DELTA</c> patching, in-place surface updates, optional pending-child placeholders,
/// optional per-run observers, and per-thread cancellation via <see cref="ActiveRunRegistry"/>.
/// </summary>
public class A2uiAguiAgent : DelegatingAIAgent
{
    private readonly IChatClient _a2uiChatClient;
    private readonly A2uiAguiAgentOptions _options;
    private readonly A2uiSurfaceEnvelopeOptions _envelope;
    private readonly ActiveRunRegistry _runRegistry;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new <see cref="A2uiAguiAgent"/> wrapping <paramref name="chatClient"/> (automatically
    /// applying <c>UseA2ui</c> if not already present in the pipeline).
    /// </summary>
    public A2uiAguiAgent(
        IChatClient chatClient,
        A2uiAguiAgentOptions options,
        ActiveRunRegistry runRegistry,
        ILoggerFactory? loggerFactory = null)
        : this(
            EnsureA2uiChatClient(chatClient, options, loggerFactory),
            options,
            runRegistry,
            loggerFactory,
            validated: true)
    {
    }

    private A2uiAguiAgent(
        IChatClient a2uiChatClient,
        A2uiAguiAgentOptions options,
        ActiveRunRegistry runRegistry,
        ILoggerFactory? loggerFactory,
        bool validated)
        : base(new ChatClientAgent(a2uiChatClient, name: options.Name, description: options.Description))
    {
        ArgumentNullException.ThrowIfNull(runRegistry);
        _ = validated;

        _a2uiChatClient = a2uiChatClient;
        _options = options;
        _envelope = options.Envelope.Clone();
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
        var runStopwatch = Stopwatch.StartNew();
        var (runInput, threadId, runId) = ResolveRunIdentity(options);
        using var runRegistration = _runRegistry.Register(threadId, runId, cancellationToken);
        var ct = runRegistration.Token;

        var state = CreateRunState(messages, runInput, threadId, runId, runStopwatch);

        if (state.Observer is not null)
        {
            foreach (var ev in state.Observer.OnRunStarting(state.RunContext))
            {
                yield return ev;
            }
        }

        _logger.LogInformation(
            "Starting A2UI AG-UI run: thread={ThreadId}, surface={SurfaceId} ({Operation}), catalog={CatalogId}, format={Format}",
            threadId,
            state.RunContext.SurfaceId,
            state.RunContext.IsUpdate ? "update" : "create",
            state.RunContext.CatalogId,
            state.RunContext.RequestedFormat.ToWireName());

        var streamEnumerator = _a2uiChatClient
            .GetStreamingResponseAsync([], state.ChatOptions, ct)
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
                    LogRunCancelled(threadId, state.RunContext.SurfaceId);
                    yield break;
                }

                if (!hasNext)
                {
                    break;
                }

                foreach (var content in streamEnumerator.Current.Contents)
                {
                    foreach (var ev in ProcessStreamContent(content, state))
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
            LogRunCancelled(threadId, state.RunContext.SurfaceId);
            yield break;
        }

        var finalUpdates = state.FinalResult is null || !state.FinalResult.Succeeded
            ? BuildFailureUpdates(state)
            : BuildSuccessUpdates(state);

        foreach (var ev in finalUpdates)
        {
            yield return ev;
        }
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

    private StreamingRunState CreateRunState(
        IEnumerable<ChatMessage> messages,
        RunAgentInput? runInput,
        string threadId,
        string runId,
        Stopwatch runStopwatch)
    {
        var defaultFormat = _options.ChatClientOptions?.DefaultFormat ?? A2uiInferenceFormat.Express;
        var requestedFormat = _options.FormatResolver?.Invoke(runInput) ?? defaultFormat;

        var historyMessages = messages.ToList();
        var latestUserPrompt = AguiConversationInspector.ExtractLatestUserText(
            runInput,
            historyMessages,
            _options.MaxPromptChars);
        var priorSurface = ResolvePriorSurface(runInput, latestUserPrompt);
        var isUpdate = priorSurface is not null;
        var surfaceId = priorSurface?.SurfaceId ?? _options.SurfaceIdGenerator();
        var conversationSummary = AguiConversationInspector.BuildConversationSummary(
            runInput,
            historyMessages,
            _envelope.ActivityType,
            _options.MaxHistoryMessages,
            _options.MaxPromptChars);

        var activeCatalog = (_options.CatalogResolver?.Invoke(runInput) ?? _options.Catalog)
            ?? throw new InvalidOperationException(
                $"No catalog could be resolved for run {runId} on thread {threadId}.");
        var rendererCapabilities = _options.RendererCapabilitiesResolver?.Invoke(runInput);

        var runContext = new A2uiAguiRunContext
        {
            ThreadId = threadId,
            RunId = runId,
            SurfaceId = surfaceId,
            CatalogId = activeCatalog.CatalogId,
            IsUpdate = isUpdate,
            RequestedFormat = requestedFormat,
            RunInput = runInput,
            RunStopwatch = runStopwatch,
        };

        var surfaceSession = new A2uiProgressiveSurfaceSession(
            surfaceId,
            activeCatalog,
            isUpdate: isUpdate,
            envelope: _envelope,
            placeholderFactory: _options.PendingChildPlaceholderFactory);

        var chatOptions = BuildChatOptions(
            runContext,
            rendererCapabilities,
            latestUserPrompt,
            conversationSummary,
            priorSurface);

        return new StreamingRunState(
            runContext,
            _options.RunObserverFactory?.Invoke(),
            surfaceSession,
            chatOptions);
    }

    private AguiPriorSurface? ResolvePriorSurface(RunAgentInput? runInput, string latestUserPrompt) =>
        _options.PriorSurfaceResolver is not null
            ? _options.PriorSurfaceResolver(runInput, latestUserPrompt)
            : AguiConversationInspector.FindTargetPriorSurface(
                runInput,
                _envelope.ActivityType,
                explicitTargetSurfaceId: null,
                latestUserPrompt,
                operationsPropertyName: _envelope.OperationsPropertyName);

    private ChatOptions BuildChatOptions(
        A2uiAguiRunContext runContext,
        JsonNode? rendererCapabilities,
        string latestUserPrompt,
        string conversationSummary,
        AguiPriorSurface? priorSurface)
    {
        var chatOptions = new ChatOptions().WithA2ui(req =>
        {
            req.SurfaceId = runContext.SurfaceId;
            req.Format = runContext.RequestedFormat;
            req.RendererCapabilities = rendererCapabilities;
            req.EmitRawTextDeltas = _options.EmitRawTextDeltas;
            req.EmitLifecycleEvents = true;
            req.AttemptMessagesTransformer = (_, ctx) =>
            {
                var userPrompt = (_options.UserPromptBuilder ?? DefaultBuildUserPrompt)(
                    latestUserPrompt,
                    conversationSummary,
                    priorSurface,
                    ctx.Format);
                return [new ChatMessage(ChatRole.User, userPrompt)];
            };
        });

        _options.ConfigureChatOptions?.Invoke(runContext, chatOptions);
        return chatOptions;
    }

    private static IEnumerable<AgentResponseUpdate> ProcessStreamContent(AIContent content, StreamingRunState state)
    {
        switch (content)
        {
            case A2uiLifecycleContent lifecycle:
                return ProcessLifecycleContent(lifecycle, state);

            case A2uiRawDeltaContent rawDelta:
                return state.Observer?.OnRawTextDelta(state.RunContext, rawDelta) ?? [];

            case TextContent textContent when !string.IsNullOrWhiteSpace(textContent.Text):
                return [A2uiSurfaceEmitter.Text(textContent.Text)];

            case A2uiMessagesContent messagesContent when messagesContent.Messages.Count > 0:
                return ProcessMessagesContent(messagesContent, state);

            case FunctionCallContent toolCall:
                return state.Observer?.OnToolCall(state.RunContext, toolCall) ?? [];

            case FunctionResultContent toolResult:
                return state.Observer?.OnToolResult(state.RunContext, toolResult) ?? [];

            case A2uiResultContent resultContent:
                state.FinalResult = resultContent.Result;
                return [];

            default:
                return [];
        }
    }

    private static IEnumerable<AgentResponseUpdate> ProcessLifecycleContent(
        A2uiLifecycleContent lifecycle,
        StreamingRunState state)
    {
        if (lifecycle.Stage == A2uiLifecycleStage.AttemptStarted)
        {
            state.CurrentFormat = lifecycle.Format;
            state.ParsedMessages.Clear();
            state.LivePaint = !state.RunContext.IsUpdate
                && !state.SurfaceSession.SurfaceCreated
                && lifecycle.Attempt == 1;
        }

        return state.Observer?.OnLifecycle(state.RunContext, lifecycle) ?? [];
    }

    private static IEnumerable<AgentResponseUpdate> ProcessMessagesContent(
        A2uiMessagesContent messagesContent,
        StreamingRunState state)
    {
        state.ParsedMessages.AddRange(messagesContent.Messages);

        if (state.Observer is not null)
        {
            foreach (var ev in state.Observer.OnMessagesReceived(state.RunContext, messagesContent))
            {
                yield return ev;
            }
        }

        if (!state.LivePaint)
        {
            yield break;
        }

        var step = state.SurfaceSession.BuildProgressiveUpdates(state.ParsedMessages);
        foreach (var paintEv in step.Updates)
        {
            yield return paintEv;
        }

        if (step.FirstPaint && state.Observer is not null)
        {
            foreach (var ev in state.Observer.OnSurfacePainted(
                state.RunContext,
                step.ComponentCount,
                progressive: true,
                isUpdate: false))
            {
                yield return ev;
            }
        }
    }

    private IEnumerable<AgentResponseUpdate> BuildFailureUpdates(StreamingRunState state)
    {
        var runContext = state.RunContext;
        var errMsg = state.FinalResult?.ErrorMessage ?? "Could not compose a valid A2UI surface.";
        _logger.LogWarning(
            "A2UI AG-UI run failed: thread={ThreadId}, surface={SurfaceId}, format={Format}, error={Error}",
            runContext.ThreadId,
            runContext.SurfaceId,
            (state.FinalResult?.Format ?? state.CurrentFormat).ToWireName(),
            errMsg);

        if (state.Observer is not null)
        {
            foreach (var ev in state.Observer.OnRunFailed(runContext, state.FinalResult, errMsg))
            {
                yield return ev;
            }
        }

        var assistantError = _options.ErrorMessageFormatter?.Invoke(errMsg)
            ?? $"Sorry, I couldn't build that UI: {errMsg}";
        yield return A2uiSurfaceEmitter.Text(assistantError);

        if (state.Observer is not null)
        {
            foreach (var ev in state.Observer.OnRunFinished(runContext, succeeded: false))
            {
                yield return ev;
            }
        }
    }

    private IEnumerable<AgentResponseUpdate> BuildSuccessUpdates(StreamingRunState state)
    {
        var runContext = state.RunContext;
        var finalResult = state.FinalResult!;
        var (finalComponents, finalData) = A2uiSurfaceStateExtractor.ExtractSurfaceState(finalResult.Messages);
        var finalStep = state.SurfaceSession.BuildFinalUpdates(finalComponents, finalData);

        foreach (var finalEv in finalStep.Updates)
        {
            yield return finalEv;
        }

        if (finalStep.FirstPaint && state.Observer is not null)
        {
            foreach (var ev in state.Observer.OnSurfacePainted(
                runContext,
                finalStep.ComponentCount,
                progressive: false,
                isUpdate: runContext.IsUpdate))
            {
                yield return ev;
            }
        }

        _logger.LogInformation(
            "Completed A2UI AG-UI run: surface={SurfaceId}, format={Format}, components={ComponentCount}, firstTokenMs={FirstTokenMs}, totalMs={TotalMs}",
            runContext.SurfaceId,
            finalResult.Format.ToWireName(),
            finalComponents.Count,
            finalResult.FirstTokenMs ?? 0,
            runContext.RunStopwatch.ElapsedMilliseconds);

        if (state.Observer is not null)
        {
            foreach (var ev in state.Observer.OnRunCompleted(runContext, finalResult, finalComponents, finalData))
            {
                yield return ev;
            }

            foreach (var ev in state.Observer.OnRunFinished(runContext, succeeded: true))
            {
                yield return ev;
            }
        }
    }

    private void LogRunCancelled(string threadId, string surfaceId) =>
        _logger.LogInformation(
            "Cancelled A2UI AG-UI run: thread={ThreadId}, surface={SurfaceId}",
            threadId,
            surfaceId);

    private sealed class StreamingRunState
    {
        public StreamingRunState(
            A2uiAguiRunContext runContext,
            IA2uiAguiRunObserver? observer,
            A2uiProgressiveSurfaceSession surfaceSession,
            ChatOptions chatOptions)
        {
            RunContext = runContext;
            Observer = observer;
            SurfaceSession = surfaceSession;
            ChatOptions = chatOptions;
            LivePaint = !runContext.IsUpdate;
            CurrentFormat = runContext.RequestedFormat;
        }

        public A2uiAguiRunContext RunContext { get; }
        public IA2uiAguiRunObserver? Observer { get; }
        public A2uiProgressiveSurfaceSession SurfaceSession { get; }
        public ChatOptions ChatOptions { get; }
        public List<JsonObject> ParsedMessages { get; } = [];
        public bool LivePaint { get; set; }
        public A2uiInferenceFormat CurrentFormat { get; set; }
        public A2uiChatResult? FinalResult { get; set; }
    }

    /// <summary>
    /// Default user prompt builder combining conversation summary, the latest user request, and any
    /// prior surface snapshot for in-place updates.
    /// </summary>
    public static string DefaultBuildUserPrompt(
        string latestUserPrompt,
        string conversationSummary,
        AguiPriorSurface? priorSurface,
        A2uiInferenceFormat format)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(conversationSummary))
        {
            sb.AppendLine("Conversation so far:");
            sb.AppendLine(conversationSummary);
            sb.AppendLine();
        }

        sb.Append("Request: ");
        sb.AppendLine(string.IsNullOrWhiteSpace(latestUserPrompt)
            ? "Create an engaging interactive UI."
            : latestUserPrompt);

        if (priorSurface is not null)
        {
            var priorJson = new JsonObject
            {
                ["surfaceId"] = priorSurface.SurfaceId,
                ["components"] = new JsonArray(priorSurface.Components.Select(c => c.DeepClone()).ToArray()),
                ["data"] = priorSurface.DataModel.DeepClone(),
            };
            var tag = format.ExpectedBlockTag();
            sb.AppendLine();
            sb.AppendLine($"Existing surface to update in place (surfaceId: {priorSurface.SurfaceId}):");
            sb.AppendLine(priorJson.ToJsonString());
            sb.AppendLine();
            sb.AppendLine($"Write the whole updated surface as one {tag} block.");
        }

        return sb.ToString().Trim();
    }

    private static IChatClient EnsureA2uiChatClient(
        IChatClient chatClient,
        A2uiAguiAgentOptions options,
        ILoggerFactory? loggerFactory)
    {
        ArgumentNullException.ThrowIfNull(chatClient);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        if (chatClient.GetService<A2uiChatClient>() is not null)
        {
            return chatClient;
        }

        return options.ChatClientOptions is null
            ? throw new InvalidOperationException(
                $"Either wrap the {nameof(IChatClient)} with UseA2ui(...) or provide {nameof(A2uiAguiAgentOptions.ChatClientOptions)}.")
            : chatClient.AsBuilder()
            .UseA2ui(options.ChatClientOptions, loggerFactory)
            .Build();
    }
}
