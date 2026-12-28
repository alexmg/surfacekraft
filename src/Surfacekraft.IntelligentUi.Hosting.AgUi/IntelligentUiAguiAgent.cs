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
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// Composite AG-UI <see cref="AIAgent"/> that implements hybrid Open Intelligent UI routing across three rails:
/// plain text (<see cref="IChatClient"/>), structured A2UI surfaces (<see cref="A2uiAguiAgent"/>),
/// and sandboxed Intelligent UI widgets (<see cref="IntelligentUiWidgetAguiAgent"/>).
/// </summary>
public class IntelligentUiAguiAgent : DelegatingAIAgent
{
    private readonly AIAgent _a2uiAgent;
    private readonly AIAgent _widgetAgent;
    private readonly IChatClient _textChatClient;
    private readonly IPresentationRouter _router;
    private readonly IntelligentUiAguiAgentOptions _options;
    private readonly ActiveRunRegistry _runRegistry;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new <see cref="IntelligentUiAguiAgent"/> composing <paramref name="a2uiAgent"/>,
    /// <paramref name="widgetAgent"/>, and <paramref name="textChatClient"/> behind <paramref name="router"/>.
    /// </summary>
    public IntelligentUiAguiAgent(
        AIAgent a2uiAgent,
        AIAgent widgetAgent,
        IChatClient textChatClient,
        IPresentationRouter router,
        IntelligentUiAguiAgentOptions options,
        ActiveRunRegistry runRegistry,
        ILoggerFactory? loggerFactory = null)
        : base(ValidateAndSelectBase(a2uiAgent, widgetAgent, textChatClient, router, options, runRegistry))
    {
        _a2uiAgent = a2uiAgent;
        _widgetAgent = widgetAgent;
        _textChatClient = textChatClient;
        _router = router;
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
        var historyList = messages.ToList();
        var (runInput, threadId, runId) = ResolveRunIdentity(options);
        var latestUserPrompt = AguiConversationInspector.ExtractLatestUserText(
            runInput,
            historyList,
            _options.MaxPromptChars);

        var routingStopwatch = Stopwatch.StartNew();
        PresentationDecision decision;
        using (var routingActivity = IntelligentUiDiagnostics.ActivitySource.StartActivity("intelligent_ui.routing"))
        {
            var explicitMode = _options.ExplicitModeResolver?.Invoke(runInput);
            if (explicitMode is { } forcedMode)
            {
                decision = forcedMode switch
                {
                    PresentationMode.Text => PresentationDecision.Text(source: "explicit"),
                    PresentationMode.A2ui => PresentationDecision.A2ui(source: "explicit"),
                    PresentationMode.IntelligentUi => PresentationDecision.IntelligentUi(source: "explicit"),
                    PresentationMode.McpApp => PresentationDecision.McpApp(source: "explicit"),
                    _ => PresentationDecision.A2ui(source: "explicit"),
                };
            }
            else if (_options.StickyA2uiSurfaceUpdates && IsStickyA2uiUpdate(runInput, latestUserPrompt))
            {
                decision = PresentationDecision.A2ui(
                    visualizationKind: "surface_update",
                    source: "sticky-a2ui");
            }
            else
            {
                var hasPriorA2ui = HasAnyPriorA2uiSurface(runInput);
                var catalogSummary = _options.CatalogSummaryResolver?.Invoke(runInput);
                var mcpAppTools = _options.McpAppToolsResolver?.Invoke(runInput);
                var routingContext = AguiPresentationRoutingContextExtensions.CreateFromAgui(
                    runInput,
                    historyList,
                    catalogSummary,
                    hasPriorA2ui,
                    availableMcpAppTools: mcpAppTools);

                using var routingRegistration = _runRegistry.Register(threadId, runId, cancellationToken);
                try
                {
                    decision = await _router
                        .RouteAsync(routingContext, routingRegistration.Token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (routingRegistration.Token.IsCancellationRequested)
                {
                    yield break;
                }
            }

            routingStopwatch.Stop();
            routingActivity?.SetTag("intelligent_ui.mode", decision.ModeWireName);
            routingActivity?.SetTag("intelligent_ui.visualization", decision.VisualizationKind);
            routingActivity?.SetTag("intelligent_ui.source", decision.Source);
            routingActivity?.SetTag("intelligent_ui.confidence", decision.Confidence);
            IntelligentUiDiagnostics.RecordRoutingDecision(decision, routingStopwatch.Elapsed.TotalMilliseconds);
        }

        _logger.LogInformation(
            "Intelligent UI routed turn: thread={ThreadId}, run={RunId}, mode={Mode}, visualization={Visualization}, source={Source}, confidence={Confidence:F2}, routingMs={RoutingMs}",
            threadId,
            runId,
            decision.ModeWireName,
            decision.VisualizationKind,
            decision.Source,
            decision.Confidence,
            routingStopwatch.ElapsedMilliseconds);

        var observer = _options.RunObserverFactory?.Invoke(runInput);
        if (observer is not null)
        {
            foreach (var ev in observer.OnRoutingDecided(threadId, runId, decision, routingStopwatch.Elapsed))
            {
                yield return ev;
            }
        }

        if (_options.EmitRoutingEvent)
        {
            var eventPayload = new JsonObject
            {
                ["mode"] = decision.ModeWireName,
                ["visualization"] = decision.VisualizationKind,
                ["confidence"] = decision.Confidence,
                ["source"] = decision.Source,
                ["elapsedMs"] = routingStopwatch.ElapsedMilliseconds,
            };
            if (!string.IsNullOrWhiteSpace(decision.Guidance))
            {
                eventPayload["guidance"] = decision.Guidance;
            }

            yield return A2uiSurfaceEmitter.CustomEvent(IntelligentUiConstants.RoutingEventName, eventPayload);
        }

        switch (decision.Mode)
        {
            case PresentationMode.A2ui:
                await foreach (var update in ApplyCollisionPolicyAsync(
                    _a2uiAgent.RunStreamingAsync(historyList, session, options, cancellationToken),
                    cancellationToken).ConfigureAwait(false))
                {
                    yield return update;
                }
                yield break;

            case PresentationMode.IntelligentUi:
                var widgetOptions = AttachRoutingDecision(options, decision);
                await foreach (var update in ApplyCollisionPolicyAsync(
                    _widgetAgent.RunStreamingAsync(historyList, session, widgetOptions, cancellationToken),
                    cancellationToken).ConfigureAwait(false))
                {
                    yield return update;
                }
                yield break;

            case PresentationMode.McpApp:
                var mcpPrompt = _options.McpAppSystemPromptResolver?.Invoke(runInput) ?? _options.McpAppSystemPrompt;
                var mcpConfigure = _options.ConfigureMcpAppChatOptions ?? _options.ConfigureTextChatOptions;
                await foreach (var update in RunDirectChatStreamingAsync(
                    runInput,
                    historyList,
                    latestUserPrompt,
                    threadId,
                    runId,
                    mcpPrompt,
                    mcpConfigure,
                    AguiConversationInspector.ExtractExtraContext(options),
                    cancellationToken).ConfigureAwait(false))
                {
                    yield return update;
                }
                yield break;

            case PresentationMode.Text:
            default:
                await foreach (var update in RunDirectChatStreamingAsync(
                    runInput,
                    historyList,
                    latestUserPrompt,
                    threadId,
                    runId,
                    _options.TextSystemPrompt,
                    _options.ConfigureTextChatOptions,
                    AguiConversationInspector.ExtractExtraContext(options),
                    cancellationToken).ConfigureAwait(false))
                {
                    yield return update;
                }
                yield break;
        }
    }

    private async IAsyncEnumerable<AgentResponseUpdate> ApplyCollisionPolicyAsync(
        IAsyncEnumerable<AgentResponseUpdate> stream,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (_options.McpAppCollisionPolicy == McpAppCollisionPolicy.AllowBoth)
        {
            await foreach (var update in stream.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                yield return update;
            }

            yield break;
        }

        var mcpAppSeen = false;
        await foreach (var update in stream.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            var activityType = AguiConversationInspector.GetActivityType(update);

            if (string.Equals(activityType, AguiConversationInspector.McpAppActivityType, StringComparison.Ordinal))
            {
                mcpAppSeen = true;
                yield return update;
                continue;
            }

            if (mcpAppSeen &&
                activityType is not null &&
                !string.Equals(activityType, AguiConversationInspector.McpAppActivityType, StringComparison.Ordinal))
            {
                continue;
            }

            yield return update;
        }
    }

    private async IAsyncEnumerable<AgentResponseUpdate> RunDirectChatStreamingAsync(
        RunAgentInput? runInput,
        IReadOnlyList<ChatMessage> historyMessages,
        string latestUserPrompt,
        string threadId,
        string runId,
        string systemPrompt,
        Action<RunAgentInput?, ChatOptions>? configureChatOptions,
        string? extraContext,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var runRegistration = _runRegistry.Register(threadId, runId, cancellationToken);
        var ct = runRegistration.Token;

        var conversation = new List<ChatMessage>
        {
            new(ChatRole.System, systemPrompt),
        };

        if (!string.IsNullOrWhiteSpace(extraContext))
        {
            conversation.Add(new ChatMessage(ChatRole.System, extraContext));
        }

        var summary = AguiConversationInspector.BuildConversationSummary(
            runInput,
            historyMessages,
            A2uiSurfaceEnvelopeOptions.DefaultActivityType,
            _options.MaxHistoryMessages,
            _options.MaxPromptChars);

        if (!string.IsNullOrWhiteSpace(summary) &&
            !string.Equals(summary.Trim(), $"user: {latestUserPrompt.Trim()}", StringComparison.Ordinal))
        {
            conversation.Add(new ChatMessage(ChatRole.System, $"Recent conversation:\n{summary}"));
        }

        conversation.Add(new ChatMessage(
            ChatRole.User,
            string.IsNullOrWhiteSpace(latestUserPrompt) ? "Hello." : latestUserPrompt));

        var chatOptions = new ChatOptions();
        configureChatOptions?.Invoke(runInput, chatOptions);

        var enumerator = _textChatClient
            .GetStreamingResponseAsync(conversation, chatOptions, ct)
            .GetAsyncEnumerator(ct);

        string? activeReasoningId = null;
        string? activeTextMessageId = null;

        try
        {
            while (true)
            {
                bool hasNext;
                try
                {
                    hasNext = await enumerator.MoveNextAsync().ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    yield break;
                }

                if (!hasNext)
                {
                    break;
                }

                foreach (var content in enumerator.Current.Contents)
                {
                    if (content is TextReasoningContent reasoning && !string.IsNullOrEmpty(reasoning.Text))
                    {
                        activeTextMessageId = null;
                        if (activeReasoningId is null)
                        {
                            activeReasoningId = $"reason-{Guid.NewGuid().ToString("N")[..12]}";
                            yield return A2uiSurfaceEmitter.ReasoningStart(activeReasoningId);
                            yield return A2uiSurfaceEmitter.ReasoningMessageStart(activeReasoningId);
                        }

                        yield return A2uiSurfaceEmitter.ReasoningMessageContent(activeReasoningId, reasoning.Text);
                    }
                    else if (content is TextContent text && !string.IsNullOrEmpty(text.Text))
                    {
                        if (activeReasoningId is not null)
                        {
                            yield return A2uiSurfaceEmitter.ReasoningMessageEnd(activeReasoningId);
                            yield return A2uiSurfaceEmitter.ReasoningEnd(activeReasoningId);
                            activeReasoningId = null;
                        }

                        activeTextMessageId ??= $"msg-{Guid.NewGuid().ToString("N")[..16]}";
                        yield return A2uiSurfaceEmitter.Text(text.Text, activeTextMessageId);
                    }
                }
            }
        }
        finally
        {
            await enumerator.DisposeAsync().ConfigureAwait(false);
        }

        if (activeReasoningId is not null)
        {
            yield return A2uiSurfaceEmitter.ReasoningMessageEnd(activeReasoningId);
            yield return A2uiSurfaceEmitter.ReasoningEnd(activeReasoningId);
        }
    }

    private bool IsStickyA2uiUpdate(RunAgentInput? runInput, string latestUserPrompt)
    {
        if (runInput is null)
        {
            return false;
        }

        if (_options.StickyA2uiUpdateDetector is not null)
        {
            return _options.StickyA2uiUpdateDetector(runInput, latestUserPrompt);
        }

        if (HasExplicitA2uiActionTarget(runInput.ForwardedProperties))
        {
            return true;
        }

        return AguiConversationInspector.FindTargetPriorSurface(
            runInput,
            A2uiSurfaceEnvelopeOptions.DefaultActivityType,
            explicitTargetSurfaceId: null,
            latestUserPrompt,
            enableEditIntentHeuristic: false) is not null;
    }

    private static bool HasExplicitA2uiActionTarget(JsonElement? forwardedProps)
    {
        if (forwardedProps is not { ValueKind: JsonValueKind.Object } root)
        {
            return false;
        }

        if (root.TryGetProperty("a2ui", out var a2ui) &&
            a2ui.ValueKind == JsonValueKind.Object &&
            (a2ui.TryGetProperty("action", out _) || a2ui.TryGetProperty("surfaceId", out _)))
        {
            return true;
        }

        if (root.TryGetProperty("copilotkit", out var ck) &&
            ck.ValueKind == JsonValueKind.Object &&
            ck.TryGetProperty("ui", out var ui) &&
            ui.ValueKind == JsonValueKind.Object &&
            (ui.TryGetProperty("action", out _) || ui.TryGetProperty("surfaceId", out _)))
        {
            return true;
        }

        return false;
    }

    private static bool HasAnyPriorA2uiSurface(RunAgentInput? runInput) =>
        runInput is not null &&
        AguiConversationInspector.ExtractSurfacesFromHistory(runInput).Count > 0;

    private static AgentRunOptions AttachRoutingDecision(AgentRunOptions? options, PresentationDecision decision)
    {
        if (options is ChatClientAgentRunOptions existing)
        {
            var clonedChatOptions = existing.ChatOptions?.Clone() ?? new ChatOptions();
            clonedChatOptions.AdditionalProperties ??= [];
            clonedChatOptions.AdditionalProperties[IntelligentUiConstants.RoutingDecisionPropertyKey] = decision;
            return new ChatClientAgentRunOptions(clonedChatOptions);
        }

        var chatOptions = new ChatOptions
        {
            AdditionalProperties = new AdditionalPropertiesDictionary
            {
                [IntelligentUiConstants.RoutingDecisionPropertyKey] = decision,
            },
        };
        return new ChatClientAgentRunOptions(chatOptions);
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

    private static AIAgent ValidateAndSelectBase(
        AIAgent a2uiAgent,
        AIAgent widgetAgent,
        IChatClient textChatClient,
        IPresentationRouter router,
        IntelligentUiAguiAgentOptions options,
        ActiveRunRegistry runRegistry)
    {
        ArgumentNullException.ThrowIfNull(a2uiAgent);
        ArgumentNullException.ThrowIfNull(widgetAgent);
        ArgumentNullException.ThrowIfNull(textChatClient);
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(runRegistry);
        options.Validate();

        return a2uiAgent;
    }
}
