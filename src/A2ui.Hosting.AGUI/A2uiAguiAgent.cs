using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using A2ui.AgentSdk.Schema;
using A2ui.Extensions.AI;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace A2ui.Hosting.AGUI;

/// <summary>
/// Configuration options for <see cref="A2uiAguiAgent"/>.
/// </summary>
public sealed class A2uiAguiAgentOptions
{
    public string Name { get; set; } = "default";
    public string Description { get; set; } = "A2UI .NET Agent";
    public A2uiCatalog? Catalog { get; set; }

    /// <summary>
    /// Optional delegate resolving the target <see cref="A2uiCatalog"/> for an incoming AG-UI request.
    /// When <c>null</c> or returning <c>null</c>, falls back to <see cref="Catalog"/>.
    /// </summary>
    public Func<RunAgentInput?, A2uiCatalog?>? CatalogResolver { get; set; }

    /// <summary>
    /// Optional delegate resolving renderer capabilities JSON for <see cref="A2ui.AgentSdk.Processor.A2uiGenerator.CreateProcessor"/>
    /// from an incoming AG-UI request.
    /// </summary>
    public Func<RunAgentInput?, JsonNode?>? RendererCapabilitiesResolver { get; set; }

    /// <summary>
    /// Optional delegate configuring per-run <see cref="ChatOptions"/> (for example, attaching catalog-scoped
    /// <see cref="AITool"/> instances or run-specific instructions).
    /// </summary>
    public Action<A2uiAguiRunContext, ChatOptions>? ConfigureChatOptions { get; set; }

    public A2uiChatClientOptions? ChatClientOptions { get; set; }

    /// <summary>
    /// Configures how surfaces are wrapped in AG-UI <c>ACTIVITY_SNAPSHOT</c> / <c>ACTIVITY_DELTA</c> events.
    /// </summary>
    public A2uiSurfaceEnvelopeOptions Envelope { get; set; } = new();

    /// <summary>
    /// Optional delegate resolving the requested <see cref="A2uiInferenceFormat"/> from incoming
    /// AG-UI <see cref="RunAgentInput"/>. Defaults to <see cref="A2uiChatClientOptions.DefaultFormat"/>
    /// (or <see cref="A2uiInferenceFormat.Express"/>).
    /// </summary>
    public Func<RunAgentInput?, A2uiInferenceFormat>? FormatResolver { get; set; }

    /// <summary>
    /// Optional delegate resolving a prior surface to update in place from the incoming AG-UI request.
    /// When <c>null</c>, falls back to <see cref="AguiConversationInspector.FindTargetPriorSurface"/>
    /// using <see cref="Envelope"/>.<see cref="A2uiSurfaceEnvelopeOptions.ActivityType"/>.
    /// </summary>
    public Func<RunAgentInput?, string, AguiPriorSurface?>? PriorSurfaceResolver { get; set; }

    /// <summary>
    /// Optional factory producing placeholder component nodes for referenced-but-unwritten child IDs
    /// during progressive streaming (for example, a skeleton or blueprint placeholder component).
    /// When <c>null</c>, only written components are emitted.
    /// </summary>
    public Func<string, JsonObject>? PendingChildPlaceholderFactory { get; set; }

    /// <summary>
    /// When <c>true</c>, requests <see cref="A2uiRawDeltaContent"/> from <see cref="A2uiChatClient"/>
    /// and forwards each chunk to <see cref="IA2uiAguiRunObserver.OnRawTextDelta"/>. Defaults to <c>false</c>.
    /// </summary>
    public bool EmitRawTextDeltas { get; set; }

    /// <summary>
    /// Optional factory creating a per-run <see cref="IA2uiAguiRunObserver"/> that can emit
    /// custom AG-UI events (such as application-specific pipeline telemetry).
    /// </summary>
    public Func<IA2uiAguiRunObserver>? RunObserverFactory { get; set; }

    /// <summary>
    /// Optional delegate constructing the user prompt sent to the model for each attempt.
    /// </summary>
    public Func<string, string, AguiPriorSurface?, A2uiInferenceFormat, string>? UserPromptBuilder { get; set; }

    /// <summary>
    /// Optional delegate formatting assistant error text when A2UI composition fails.
    /// </summary>
    public Func<string, string>? ErrorMessageFormatter { get; set; }

    /// <summary>
    /// Generator for new surface IDs when creating a new surface.
    /// </summary>
    public Func<string> SurfaceIdGenerator { get; set; } = static () => $"ui-{Guid.NewGuid().ToString("N")[..6]}";

    public int MaxHistoryMessages { get; set; } = AguiConversationInspector.DefaultMaxHistoryMessages;
    public int MaxPromptChars { get; set; } = AguiConversationInspector.DefaultMaxPromptChars;

    internal void Validate()
    {
        if (Catalog is null && CatalogResolver is null)
        {
            throw new InvalidOperationException(
                $"Either {nameof(Catalog)} or {nameof(CatalogResolver)} must be configured on {nameof(A2uiAguiAgentOptions)}.");
        }

        if (Envelope is null)
        {
            throw new InvalidOperationException($"{nameof(Envelope)} cannot be null.");
        }

        if (string.IsNullOrWhiteSpace(Envelope.OperationsPropertyName))
        {
            throw new InvalidOperationException(
                $"{nameof(Envelope)}.{nameof(A2uiSurfaceEnvelopeOptions.OperationsPropertyName)} cannot be null or whitespace.");
        }

        if (SurfaceIdGenerator is null)
        {
            throw new InvalidOperationException($"{nameof(SurfaceIdGenerator)} cannot be null.");
        }
    }
}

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

    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var runStopwatch = Stopwatch.StartNew();
        RunAgentInput? runInput = null;
        if (options is ChatClientAgentRunOptions { ChatOptions: { } runChatOptions })
        {
            runChatOptions.TryGetRunAgentInput(out runInput);
        }

        var threadId = runInput?.ThreadId ?? Guid.NewGuid().ToString("N");
        var runId = runInput?.RunId ?? Guid.NewGuid().ToString("N");
        using var runRegistration = _runRegistry.Register(threadId, runId, cancellationToken);
        var ct = runRegistration.Token;

        var defaultFormat = _options.ChatClientOptions?.DefaultFormat ?? A2uiInferenceFormat.Express;
        var requestedFormat = _options.FormatResolver?.Invoke(runInput) ?? defaultFormat;

        var historyMessages = messages.ToList();
        var latestUserPrompt = AguiConversationInspector.ExtractLatestUserText(
            runInput,
            historyMessages,
            _options.MaxPromptChars);
        var priorSurface = _options.PriorSurfaceResolver is not null
            ? _options.PriorSurfaceResolver(runInput, latestUserPrompt)
            : AguiConversationInspector.FindTargetPriorSurface(
                runInput,
                _envelope.ActivityType,
                explicitTargetSurfaceId: null,
                latestUserPrompt,
                operationsPropertyName: _envelope.OperationsPropertyName);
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

        var observer = _options.RunObserverFactory?.Invoke();
        if (observer is not null)
        {
            foreach (var ev in observer.OnRunStarting(runContext))
            {
                yield return ev;
            }
        }

        _logger.LogInformation(
            "Starting A2UI AG-UI run: thread={ThreadId}, surface={SurfaceId} ({Operation}), catalog={CatalogId}, format={Format}",
            threadId,
            surfaceId,
            isUpdate ? "update" : "create",
            activeCatalog.CatalogId,
            requestedFormat.ToWireName());

        var surfaceSession = new A2uiProgressiveSurfaceSession(
            surfaceId,
            activeCatalog,
            isUpdate: isUpdate,
            envelope: _envelope,
            placeholderFactory: _options.PendingChildPlaceholderFactory);

        var chatOptions = new ChatOptions().WithA2ui(req =>
        {
            req.SurfaceId = surfaceId;
            req.Format = requestedFormat;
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

        var parsedMessages = new List<JsonObject>();
        var livePaint = !isUpdate;
        var currentFormat = requestedFormat;
        A2uiChatResult? finalResult = null;

        var streamEnumerator = _a2uiChatClient
            .GetStreamingResponseAsync([], chatOptions, ct)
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
                        "Cancelled A2UI AG-UI run: thread={ThreadId}, surface={SurfaceId}",
                        threadId,
                        surfaceId);
                    yield break;
                }

                if (!hasNext)
                {
                    break;
                }

                var update = streamEnumerator.Current;

                foreach (var content in update.Contents)
                {
                    switch (content)
                    {
                        case A2uiLifecycleContent lifecycle:
                            if (lifecycle.Stage == A2uiLifecycleStage.AttemptStarted)
                            {
                                currentFormat = lifecycle.Format;
                                parsedMessages.Clear();
                                livePaint = !isUpdate && !surfaceSession.SurfaceCreated && lifecycle.Attempt == 1;
                            }

                            if (observer is not null)
                            {
                                foreach (var ev in observer.OnLifecycle(runContext, lifecycle))
                                {
                                    yield return ev;
                                }
                            }

                            break;

                        case A2uiRawDeltaContent rawDelta:
                            if (observer is not null)
                            {
                                foreach (var ev in observer.OnRawTextDelta(runContext, rawDelta))
                                {
                                    yield return ev;
                                }
                            }

                            break;

                        case TextContent textContent when !string.IsNullOrWhiteSpace(textContent.Text):
                            yield return A2uiSurfaceEmitter.Text(textContent.Text);
                            break;

                        case A2uiMessagesContent messagesContent when messagesContent.Messages.Count > 0:
                            parsedMessages.AddRange(messagesContent.Messages);
                            if (observer is not null)
                            {
                                foreach (var ev in observer.OnMessagesReceived(runContext, messagesContent))
                                {
                                    yield return ev;
                                }
                            }

                            if (livePaint)
                            {
                                var step = surfaceSession.BuildProgressiveUpdates(parsedMessages);
                                foreach (var paintEv in step.Updates)
                                {
                                    yield return paintEv;
                                }

                                if (step.FirstPaint && observer is not null)
                                {
                                    foreach (var ev in observer.OnSurfacePainted(
                                        runContext,
                                        step.ComponentCount,
                                        progressive: true,
                                        isUpdate: false))
                                    {
                                        yield return ev;
                                    }
                                }
                            }

                            break;

                        case FunctionCallContent toolCall:
                            if (observer is not null)
                            {
                                foreach (var ev in observer.OnToolCall(runContext, toolCall))
                                {
                                    yield return ev;
                                }
                            }

                            break;

                        case FunctionResultContent toolResult:
                            if (observer is not null)
                            {
                                foreach (var ev in observer.OnToolResult(runContext, toolResult))
                                {
                                    yield return ev;
                                }
                            }

                            break;

                        case A2uiResultContent resultContent:
                            finalResult = resultContent.Result;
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
            _logger.LogInformation("Cancelled A2UI AG-UI run: thread={ThreadId}, surface={SurfaceId}", threadId, surfaceId);
            yield break;
        }

        if (finalResult is null || !finalResult.Succeeded)
        {
            var errMsg = finalResult?.ErrorMessage ?? "Could not compose a valid A2UI surface.";
            _logger.LogWarning(
                "A2UI AG-UI run failed: thread={ThreadId}, surface={SurfaceId}, format={Format}, error={Error}",
                threadId,
                surfaceId,
                (finalResult?.Format ?? currentFormat).ToWireName(),
                errMsg);

            if (observer is not null)
            {
                foreach (var ev in observer.OnRunFailed(runContext, finalResult, errMsg))
                {
                    yield return ev;
                }
            }

            var assistantError = _options.ErrorMessageFormatter?.Invoke(errMsg)
                ?? $"Sorry, I couldn't build that UI: {errMsg}";
            yield return A2uiSurfaceEmitter.Text(assistantError);

            if (observer is not null)
            {
                foreach (var ev in observer.OnRunFinished(runContext, succeeded: false))
                {
                    yield return ev;
                }
            }

            yield break;
        }

        var (finalComponents, finalData) = A2uiSurfaceStateExtractor.ExtractSurfaceState(finalResult.Messages);
        var finalStep = surfaceSession.BuildFinalUpdates(finalComponents, finalData);

        foreach (var finalEv in finalStep.Updates)
        {
            yield return finalEv;
        }

        if (finalStep.FirstPaint && observer is not null)
        {
            foreach (var ev in observer.OnSurfacePainted(
                runContext,
                finalStep.ComponentCount,
                progressive: false,
                isUpdate: isUpdate))
            {
                yield return ev;
            }
        }

        _logger.LogInformation(
            "Completed A2UI AG-UI run: surface={SurfaceId}, format={Format}, components={ComponentCount}, firstTokenMs={FirstTokenMs}, totalMs={TotalMs}",
            surfaceId,
            finalResult.Format.ToWireName(),
            finalComponents.Count,
            finalResult.FirstTokenMs ?? 0,
            runStopwatch.ElapsedMilliseconds);

        if (observer is not null)
        {
            foreach (var ev in observer.OnRunCompleted(runContext, finalResult, finalComponents, finalData))
            {
                yield return ev;
            }

            foreach (var ev in observer.OnRunFinished(runContext, succeeded: true))
            {
                yield return ev;
            }
        }
    }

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
