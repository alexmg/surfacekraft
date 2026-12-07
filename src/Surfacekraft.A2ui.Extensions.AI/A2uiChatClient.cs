using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// A <see cref="DelegatingChatClient"/> middleware that injects A2UI prompt snippets,
/// streams responses through <see cref="A2uiRequestProcessor.OpenStream"/>, applies optional
/// macro expansion and post-processing, handles compile/validation retries and Express-to-DirectJson
/// fallback, and emits structured <c>Surfacekraft.A2ui.AgentSdk</c> OpenTelemetry traces, metrics, and logs.
/// </summary>
public sealed partial class A2uiChatClient : DelegatingChatClient
{
    private readonly A2uiChatClientOptions _options;
    private readonly ILogger<A2uiChatClient> _logger;

    /// <summary>
    /// Initializes a new <see cref="A2uiChatClient"/> wrapping <paramref name="innerClient"/> with the specified <paramref name="options"/>.
    /// </summary>
    public A2uiChatClient(
        IChatClient innerClient,
        A2uiChatClientOptions options,
        ILoggerFactory? loggerFactory = null)
        : base(innerClient)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _options = options.Clone();
        var effectiveLoggerFactory = loggerFactory ?? _options.LoggerFactory;
        _logger = effectiveLoggerFactory is not null
            ? effectiveLoggerFactory.CreateLogger<A2uiChatClient>()
            : NullLogger<A2uiChatClient>.Instance;
    }

    /// <inheritdoc />
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var updates = new List<ChatResponseUpdate>();
        A2uiChatResult? a2uiResult = null;

        await foreach (var update in GetStreamingResponseAsync(messages, options, cancellationToken)
            .ConfigureAwait(false))
        {
            updates.Add(update);
            if (update.GetA2uiResult() is { } result)
            {
                a2uiResult = result;
            }
        }

        var response = updates.ToChatResponse();
        if (a2uiResult is not null)
        {
            response.AdditionalProperties ??= new AdditionalPropertiesDictionary();
            response.AdditionalProperties[A2uiChatProperties.ResultKey] = a2uiResult;
        }

        return response;
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        options.TryGetA2uiOptions(out var requestOptions);

        var surfaceId = !string.IsNullOrWhiteSpace(requestOptions?.SurfaceId)
            ? requestOptions.SurfaceId!
            : !string.IsNullOrWhiteSpace(_options.DefaultSurfaceId)
                ? _options.DefaultSurfaceId!
                : _options.SurfaceIdGenerator();

        var requestedFormat = requestOptions?.Format ?? _options.DefaultFormat;
        var maxRetries = requestOptions?.MaxCompileRetries ?? _options.MaxCompileRetries;
        if (maxRetries < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), maxRetries, "MaxCompileRetries cannot be negative.");
        }

        var enableFallback = requestOptions?.EnableExpressToDirectJsonFallback ?? _options.EnableExpressToDirectJsonFallback;
        var requireComponents = requestOptions?.RequireComponents ?? _options.RequireComponents;
        var injectPromptSnippet = requestOptions?.InjectPromptSnippet ?? _options.InjectPromptSnippet;
        var emitRawTextDeltas = requestOptions?.EmitRawTextDeltas ?? _options.EmitRawTextDeltas;
        var emitLifecycleEvents = requestOptions?.EmitLifecycleEvents ?? _options.EmitLifecycleEvents;
        var systemPromptBuilder = requestOptions?.SystemPromptBuilder ?? _options.SystemPromptBuilder;
        var attemptMessagesTransformer = requestOptions?.AttemptMessagesTransformer ?? _options.AttemptMessagesTransformer;
        var capabilities = requestOptions?.RendererCapabilities ?? _options.DefaultRendererCapabilities;
        var rendererState = requestOptions?.RendererState;

        var originalMessages = messages.ToList();
        var stopwatch = Stopwatch.StartNew();
        var startTimestamp = Stopwatch.GetTimestamp();

        using var activity = A2uiChatDiagnostics.ActivitySource.StartActivity("a2ui.chat");
        activity?.SetTag("a2ui.surface_id", surfaceId);
        activity?.SetTag("a2ui.requested_format", requestedFormat.ToDiagnosticName());
        activity?.SetTag("a2ui.max_retries", maxRetries);
        activity?.SetTag("a2ui.fallback_enabled", enableFallback);

        A2uiChatDiagnostics.ChatStarted(
            _logger,
            surfaceId,
            requestedFormat.ToDiagnosticName(),
            maxRetries,
            enableFallback);

        var activeFormat = requestedFormat;
        var totalAttempts = 0;
        var retryCount = 0;
        var usedFallback = false;
        string? expressFallbackError = null;
        long? overallFirstTokenMs = null;
        string? lastError = null;
        var lastRawReply = string.Empty;
        IReadOnlyList<JsonObject> finalMessages = [];
        var succeeded = false;
        var passthroughToolCall = false;

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var initialContext = new A2uiRequestContext(
                    surfaceId,
                    activeFormat,
                    capabilities,
                    rendererState,
                    Attempt: 1,
                    IsFallback: usedFallback,
                    ChatOptions: options);

                var processor = CreateProcessor(initialContext);
                var (conversation, forwardOptions) = PrepareConversation(
                    originalMessages,
                    options,
                    processor,
                    initialContext,
                    injectPromptSnippet,
                    systemPromptBuilder,
                    attemptMessagesTransformer);

                var formatSucceeded = false;
                var formatInnerException = false;

                for (var attempt = 1; attempt <= 1 + maxRetries; attempt++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    totalAttempts++;

                    var attemptContext = initialContext with { Attempt = attempt };

                    if (emitLifecycleEvents)
                    {
                        yield return CreateContentUpdate(new A2uiLifecycleContent(
                            A2uiLifecycleStage.AttemptStarted,
                            activeFormat,
                            surfaceId,
                            attempt,
                            usedFallback));
                    }

                    var attemptState = new AttemptState();
                    await foreach (var update in StreamSingleAttemptAsync(
                        processor,
                        attemptContext,
                        conversation,
                        forwardOptions,
                        stopwatch,
                        requireComponents,
                        emitRawTextDeltas,
                        emitLifecycleEvents,
                        attemptState,
                        cancellationToken).ConfigureAwait(false))
                    {
                        yield return update;
                    }

                    overallFirstTokenMs ??= attemptState.FirstTokenMs;
                    lastRawReply = attemptState.RawReply;

                    if (attemptState.PassthroughToolCall)
                    {
                        passthroughToolCall = true;
                        succeeded = true;
                        formatSucceeded = true;
                        break;
                    }

                    if (attemptState.Succeeded)
                    {
                        succeeded = true;
                        formatSucceeded = true;
                        finalMessages = attemptState.ParsedMessages;
                        break;
                    }

                    lastError = attemptState.ErrorMessage ?? "The reply did not compile.";

                    if (attemptState.InnerException is not null)
                    {
                        formatInnerException = true;
                        break;
                    }

                    var hasRetryRemaining = attempt <= maxRetries;
                    if (hasRetryRemaining)
                    {
                        retryCount++;
                        A2uiChatDiagnostics.ChatRetries.Add(
                            1,
                            new KeyValuePair<string, object?>("a2ui.format", activeFormat.ToDiagnosticName()));
                        A2uiChatDiagnostics.ChatRetrying(
                            _logger,
                            activeFormat.ToDiagnosticName(),
                            attempt,
                            surfaceId,
                            lastError);

                        if (emitLifecycleEvents)
                        {
                            yield return CreateContentUpdate(new A2uiLifecycleContent(
                                A2uiLifecycleStage.ValidationFailed,
                                activeFormat,
                                surfaceId,
                                attempt,
                                usedFallback,
                                errorMessage: lastError,
                                willRetry: true));
                        }

                        var retryPrompt = BuildRetryPrompt(
                            new A2uiRetryPromptContext(
                                activeFormat,
                                surfaceId,
                                lastError,
                                attemptState.RawReply,
                                FailedAttempt: attempt,
                                NextAttempt: attempt + 1),
                            processor);

                        conversation.Add(new ChatMessage(ChatRole.Assistant, attemptState.RawReply));
                        conversation.Add(new ChatMessage(ChatRole.User, retryPrompt));
                    }
                }

                if (formatSucceeded || formatInnerException)
                {
                    break;
                }

                if (activeFormat == A2uiInferenceFormat.Express && enableFallback)
                {
                    usedFallback = true;
                    expressFallbackError = lastError;
                    A2uiChatDiagnostics.ChatFallbacks.Add(
                        1,
                        new KeyValuePair<string, object?>("a2ui.from", "express"),
                        new KeyValuePair<string, object?>("a2ui.to", "direct_json"));
                    A2uiChatDiagnostics.ChatFallingBack(
                        _logger,
                        surfaceId,
                        lastError ?? "Unknown compilation error");

                    if (emitLifecycleEvents)
                    {
                        yield return CreateContentUpdate(new A2uiLifecycleContent(
                            A2uiLifecycleStage.FallbackToDirectJson,
                            activeFormat,
                            surfaceId,
                            totalAttempts,
                            isFallback: false,
                            errorMessage: lastError,
                            willRetry: true));
                    }

                    activeFormat = A2uiInferenceFormat.DirectJson;
                    continue;
                }

                break;
            }
        }
        finally
        {
            if (cancellationToken.IsCancellationRequested && !succeeded)
            {
                var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
                activity?.SetTag("a2ui.format", activeFormat.ToDiagnosticName());
                activity?.SetTag("a2ui.attempts", totalAttempts);
                activity?.SetTag("a2ui.fallback", usedFallback);
                if (usedFallback && !string.IsNullOrEmpty(expressFallbackError))
                {
                    activity?.SetTag("a2ui.fallback_reason", expressFallbackError);
                }
                activity?.SetTag("a2ui.result", "cancelled");

                A2uiChatDiagnostics.ChatDurationMs.Record(
                    elapsedMs,
                    new KeyValuePair<string, object?>("a2ui.format", activeFormat.ToDiagnosticName()),
                    new KeyValuePair<string, object?>("a2ui.result", "cancelled"));
                A2uiChatDiagnostics.ChatRequests.Add(
                    1,
                    new KeyValuePair<string, object?>("a2ui.format", activeFormat.ToDiagnosticName()),
                    new KeyValuePair<string, object?>("a2ui.fallback", usedFallback),
                    new KeyValuePair<string, object?>("a2ui.result", "cancelled"));
                A2uiChatDiagnostics.ChatCancelled(_logger, surfaceId, activeFormat.ToDiagnosticName(), totalAttempts);
            }
        }

        if (passthroughToolCall)
        {
            yield break;
        }

        var totalElapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        var chatResult = new A2uiChatResult
        {
            Succeeded = succeeded,
            SurfaceId = surfaceId,
            RequestedFormat = requestedFormat,
            Format = activeFormat,
            Messages = finalMessages,
            RawReply = lastRawReply,
            ErrorMessage = succeeded ? null : (lastError ?? "Could not compose a valid A2UI surface."),
            Attempts = totalAttempts,
            RetryCount = retryCount,
            UsedFallback = usedFallback,
            FirstTokenMs = overallFirstTokenMs,
            TotalMs = stopwatch.ElapsedMilliseconds,
        };

        var resultTag = succeeded ? "ok" : "error";
        activity?.SetTag("a2ui.format", activeFormat.ToDiagnosticName());
        activity?.SetTag("a2ui.attempts", totalAttempts);
        activity?.SetTag("a2ui.retries", retryCount);
        activity?.SetTag("a2ui.fallback", usedFallback);
        if (usedFallback && !string.IsNullOrEmpty(expressFallbackError))
        {
            activity?.SetTag("a2ui.fallback_reason", expressFallbackError);
        }
        activity?.SetTag("a2ui.messages.count", finalMessages.Count);
        activity?.SetTag("a2ui.result", resultTag);

        if (!succeeded)
        {
            A2uiChatDiagnostics.RecordError(activity, chatResult.ErrorMessage!);
        }

        A2uiChatDiagnostics.ChatDurationMs.Record(
            totalElapsedMs,
            new KeyValuePair<string, object?>("a2ui.format", activeFormat.ToDiagnosticName()),
            new KeyValuePair<string, object?>("a2ui.result", resultTag));
        A2uiChatDiagnostics.ChatRequests.Add(
            1,
            new KeyValuePair<string, object?>("a2ui.format", activeFormat.ToDiagnosticName()),
            new KeyValuePair<string, object?>("a2ui.fallback", usedFallback),
            new KeyValuePair<string, object?>("a2ui.result", resultTag));

        if (succeeded)
        {
            A2uiChatDiagnostics.ChatCompleted(
                _logger,
                surfaceId,
                activeFormat.ToDiagnosticName(),
                totalAttempts,
                usedFallback,
                finalMessages.Count,
                totalElapsedMs);
        }
        else
        {
            A2uiChatDiagnostics.ChatFailed(
                _logger,
                surfaceId,
                activeFormat.ToDiagnosticName(),
                totalAttempts,
                usedFallback,
                chatResult.ErrorMessage!);
        }

        if (emitLifecycleEvents)
        {
            yield return CreateContentUpdate(new A2uiLifecycleContent(
                succeeded ? A2uiLifecycleStage.Completed : A2uiLifecycleStage.Failed,
                activeFormat,
                surfaceId,
                totalAttempts,
                usedFallback,
                errorMessage: chatResult.ErrorMessage,
                firstTokenMs: overallFirstTokenMs));
        }

        var resultUpdate = CreateContentUpdate(new A2uiResultContent(chatResult));
        resultUpdate.AdditionalProperties ??= new AdditionalPropertiesDictionary();
        resultUpdate.AdditionalProperties[A2uiChatProperties.ResultKey] = chatResult;
        yield return resultUpdate;
    }

    private async IAsyncEnumerable<ChatResponseUpdate> StreamSingleAttemptAsync(
        A2uiRequestProcessor processor,
        A2uiRequestContext context,
        IReadOnlyList<ChatMessage> conversation,
        ChatOptions? forwardOptions,
        Stopwatch stopwatch,
        bool requireComponents,
        bool emitRawTextDeltas,
        bool emitLifecycleEvents,
        AttemptState state,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var rawText = new StringBuilder();
        var parsedMessages = new List<JsonObject>();
        string? streamError = null;
        long? firstTokenMs = null;
        var sawToolCall = false;

        var sdkStream = processor.OpenStream(
            wrapped: _options.Wrapped,
            state: context.RendererState,
            afterRejectedBlock: _options.AfterRejectedBlock);
        using var sdkStreamScope = sdkStream as IDisposable;

        var enumerator = InnerClient
            .GetStreamingResponseAsync(conversation, forwardOptions, cancellationToken)
            .GetAsyncEnumerator(cancellationToken);

        try
        {
            while (true)
            {
                bool hasNext;
                try
                {
                    hasNext = await enumerator.MoveNextAsync().ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    A2uiChatDiagnostics.InnerStreamError(
                        _logger,
                        ex,
                        context.Format.ToDiagnosticName(),
                        context.Attempt,
                        context.SurfaceId);
                    state.InnerException = ex;
                    state.ErrorMessage = $"Model error: {ex.Message}";
                    state.RawReply = rawText.ToString();
                    state.FirstTokenMs = firstTokenMs;
                    yield break;
                }

                if (!hasNext)
                {
                    break;
                }

                var innerUpdate = enumerator.Current;

                // Forward non-text contents (such as UsageContent, FunctionCallContent, FunctionResultContent)
                var nonTextContents = ExtractNonTextContents(innerUpdate);
                if (nonTextContents.Count > 0)
                {
                    if (nonTextContents.Any(c => c is FunctionCallContent))
                    {
                        sawToolCall = true;
                    }

                    yield return CloneUpdateWithContents(innerUpdate, nonTextContents);
                }

                var delta = innerUpdate.Text;
                if (string.IsNullOrEmpty(delta))
                {
                    continue;
                }

                if (firstTokenMs is null)
                {
                    firstTokenMs = stopwatch.ElapsedMilliseconds;
                    if (emitLifecycleEvents)
                    {
                        yield return CreateContentUpdate(new A2uiLifecycleContent(
                            A2uiLifecycleStage.FirstToken,
                            context.Format,
                            context.SurfaceId,
                            context.Attempt,
                            context.IsFallback,
                            firstTokenMs: firstTokenMs));
                    }
                }

                rawText.Append(delta);

                if (emitRawTextDeltas)
                {
                    yield return CreateContentUpdate(new A2uiRawDeltaContent(
                        delta,
                        context.Format,
                        context.SurfaceId,
                        context.Attempt,
                        context.IsFallback));
                }

                if (streamError is null)
                {
                    IReadOnlyList<StreamPart> readyParts;
                    try
                    {
                        readyParts = sdkStream.Feed(delta);
                    }
                    catch (Exception ex)
                    {
                        streamError = ex.Message;
                        readyParts = [];
                    }

                    foreach (var part in readyParts)
                    {
                        if (part is ErrorPart errPart)
                        {
                            streamError = errPart.Error.Message;
                        }
                        else if (part is TextPart textPart && !string.IsNullOrEmpty(textPart.Text))
                        {
                            yield return new ChatResponseUpdate(ChatRole.Assistant, textPart.Text);
                        }
                        else if (part is A2uiPart a2uiPart && a2uiPart.A2ui.Count > 0)
                        {
                            var processedOps = PostProcessMessages(a2uiPart.A2ui, processor, context);
                            parsedMessages.AddRange(processedOps);
                            yield return CreateContentUpdate(new A2uiMessagesContent(
                                processedOps,
                                context.Format,
                                context.SurfaceId,
                                context.Attempt,
                                context.IsFallback,
                                rawMessages: a2uiPart.A2ui));
                        }
                    }
                }
            }
        }
        finally
        {
            await enumerator.DisposeAsync().ConfigureAwait(false);
        }

        if (sawToolCall && rawText.Length == 0 && parsedMessages.Count == 0)
        {
            state.PassthroughToolCall = true;
            state.Succeeded = true;
            state.FirstTokenMs = firstTokenMs;
            yield break;
        }

        if (streamError is null)
        {
            IReadOnlyList<StreamPart> finalParts;
            try
            {
                finalParts = sdkStream.Close();
            }
            catch (Exception ex)
            {
                streamError = ex.Message;
                finalParts = [];
            }

            foreach (var part in finalParts)
            {
                if (part is ErrorPart errPart)
                {
                    streamError = errPart.Error.Message;
                }
                else if (part is TextPart textPart && !string.IsNullOrEmpty(textPart.Text))
                {
                    yield return new ChatResponseUpdate(ChatRole.Assistant, textPart.Text);
                }
                else if (part is A2uiPart a2uiPart && a2uiPart.A2ui.Count > 0)
                {
                    var processedOps = PostProcessMessages(a2uiPart.A2ui, processor, context);
                    parsedMessages.AddRange(processedOps);
                    yield return CreateContentUpdate(new A2uiMessagesContent(
                        processedOps,
                        context.Format,
                        context.SurfaceId,
                        context.Attempt,
                        context.IsFallback,
                        rawMessages: a2uiPart.A2ui));
                }
            }
        }

        var fullText = rawText.ToString();

        // When streaming reported an error, re-parse the full reply to obtain exact line/column diagnostics.
        if (streamError is not null)
        {
            try
            {
                processor.ParseResponse(fullText, wrapped: _options.Wrapped, state: context.RendererState);
            }
            catch (A2uiError parseErr)
            {
                streamError = parseErr.Message;
            }
            catch (Exception ex)
            {
                streamError = ex.Message;
            }
        }

        state.RawReply = fullText;
        state.FirstTokenMs = firstTokenMs;

        if (streamError is not null)
        {
            state.ErrorMessage = streamError;
            yield break;
        }

        if (requireComponents && !ContainsComponents(parsedMessages))
        {
            state.ErrorMessage =
                $"The reply contained no valid {context.Format.ExpectedBlockTag()} block with components.";
            yield break;
        }

        state.ParsedMessages = parsedMessages;
        state.Succeeded = true;
    }

    private A2uiRequestProcessor CreateProcessor(A2uiRequestContext context)
    {
        if (_options.ProcessorFactory is not null)
        {
            return _options.ProcessorFactory(context);
        }

        var generator = _options.Generator!;
        var capabilities = context.RendererCapabilities ?? BuildDefaultCapabilities(generator);
        InferenceFormatFactory formatFactory = context.Format == A2uiInferenceFormat.DirectJson
            ? new DirectJsonFormatFactory()
            : new ExpressFormatFactory(surfaceId: context.SurfaceId);

        return generator.CreateProcessor(capabilities, formatFactory, context.RendererState);
    }

    private static JsonObject BuildDefaultCapabilities(A2uiGenerator generator)
    {
        var caps = new JsonObject();
        foreach (var group in generator.Catalogs
            .Select(c => c.TransformedCatalog)
            .GroupBy(c => c.Version.WireValue(), StringComparer.Ordinal))
        {
            var ids = new JsonArray();
            foreach (var catalog in group)
            {
                ids.Add((JsonNode)catalog.CatalogId);
            }

            caps[group.Key] = new JsonObject
            {
                ["supportedCatalogIds"] = ids,
            };
        }

        return caps;
    }

    private static (List<ChatMessage> Conversation, ChatOptions? ForwardOptions) PrepareConversation(
        IReadOnlyList<ChatMessage> originalMessages,
        ChatOptions? options,
        A2uiRequestProcessor processor,
        A2uiRequestContext context,
        bool injectPromptSnippet,
        Func<A2uiPromptContext, string>? systemPromptBuilder,
        Func<IReadOnlyList<ChatMessage>, A2uiRequestContext, IReadOnlyList<ChatMessage>>? attemptMessagesTransformer)
    {
        var baseMessages = attemptMessagesTransformer is not null
            ? attemptMessagesTransformer(originalMessages, context).ToList()
            : originalMessages.Select(CloneMessage).ToList();

        ChatOptions? forwardOptions = null;
        string? instructionsFromOptions = null;

        if (options is not null)
        {
            forwardOptions = options.Clone();
            forwardOptions.AdditionalProperties?.Remove(A2uiChatProperties.RequestOptionsKey);
            if (injectPromptSnippet && !string.IsNullOrWhiteSpace(forwardOptions.Instructions))
            {
                instructionsFromOptions = forwardOptions.Instructions;
                forwardOptions.Instructions = null;
            }
        }

        if (!injectPromptSnippet)
        {
            return (baseMessages, forwardOptions);
        }

        var snippet = processor.PromptSnippet;
        var existingSystemIndex = baseMessages.FindIndex(m => m.Role == ChatRole.System);
        var existingSystemText = existingSystemIndex >= 0
            ? baseMessages[existingSystemIndex].Text
            : instructionsFromOptions;

        if (existingSystemIndex >= 0 && !string.IsNullOrWhiteSpace(instructionsFromOptions))
        {
            existingSystemText = string.IsNullOrWhiteSpace(existingSystemText)
                ? instructionsFromOptions
                : $"{instructionsFromOptions}\n\n{existingSystemText}";
        }

        string composedSystemPrompt;
        if (systemPromptBuilder is not null)
        {
            composedSystemPrompt = systemPromptBuilder(new A2uiPromptContext(
                snippet,
                context.SurfaceId,
                context.Format,
                existingSystemText,
                processor));
        }
        else if (!string.IsNullOrWhiteSpace(existingSystemText))
        {
            composedSystemPrompt = $"{existingSystemText.TrimEnd()}\n\n{snippet}";
        }
        else
        {
            composedSystemPrompt = snippet;
        }

        var systemMessage = new ChatMessage(ChatRole.System, composedSystemPrompt);
        if (existingSystemIndex >= 0)
        {
            baseMessages[existingSystemIndex] = systemMessage;
        }
        else
        {
            baseMessages.Insert(0, systemMessage);
        }

        return (baseMessages, forwardOptions);
    }

    private IReadOnlyList<JsonObject> PostProcessMessages(
        IReadOnlyList<JsonObject> rawOps,
        A2uiRequestProcessor processor,
        A2uiRequestContext context)
    {
        var current = rawOps;

        if (_options.MacroExpander is { } expander && current.Count > 0)
        {
            var catalogId = processor.ActiveCatalogs.Count > 0
                ? processor.ActiveCatalogs[0].CatalogId
                : null;
            var surfaceCatalogs = new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                [context.SurfaceId] = catalogId,
            };

            foreach (var op in current)
            {
                foreach (var key in new[] { "createSurface", "updateComponents" })
                {
                    if (op[key] is JsonObject body &&
                        body["surfaceId"] is JsonValue sidVal &&
                        sidVal.TryGetValue<string>(out var opSurfaceId) &&
                        !string.IsNullOrEmpty(opSurfaceId))
                    {
                        surfaceCatalogs[opSurfaceId] = catalogId;
                    }
                }
            }

            current = expander.TransformToTransport(current, surfaceCatalogs: surfaceCatalogs);
        }

        if (_options.MessagePostProcessor is { } postProcessor)
        {
            current = postProcessor(current, context);
        }

        return current;
    }

    [GeneratedRegex(@"Invalid JSON at (?<pos>\d+):", RegexOptions.Compiled)]
    private static partial Regex InvalidJsonOffsetRegex();

    private string BuildRetryPrompt(A2uiRetryPromptContext context, A2uiRequestProcessor? processor = null)
    {
        if (_options.RetryPromptBuilder is not null)
        {
            return _options.RetryPromptBuilder(context);
        }

        var locationHint = context.Format == A2uiInferenceFormat.DirectJson
            ? TryFormatJsonErrorContext(context.ErrorMessage, context.RawReply, processor, _options.Wrapped)
            : null;

        if (!string.IsNullOrEmpty(locationHint))
        {
            return $"That did not compile: {context.ErrorMessage}\n{locationHint}\nReply with the whole corrected {context.Format.ExpectedBlockTag()} block.";
        }

        return $"That did not compile: {context.ErrorMessage}\nReply with the whole corrected {context.Format.ExpectedBlockTag()} block.";
    }

    private static string? TryFormatJsonErrorContext(
        string? errorMessage,
        string? rawReply,
        A2uiRequestProcessor? processor,
        bool wrapped)
    {
        if (string.IsNullOrEmpty(errorMessage) || string.IsNullOrEmpty(rawReply))
        {
            return null;
        }

        var match = InvalidJsonOffsetRegex().Match(errorMessage);
        if (!match.Success || !int.TryParse(match.Groups["pos"].Value, out var pos) || pos < 0)
        {
            return null;
        }

        try
        {
            var candidates = new List<string>();
            if (wrapped && processor is not null)
            {
                var parser = processor.Format.CreateParser();
                foreach (var part in parser.Unwrap(rawReply))
                {
                    if (part.Part is RawA2uiPart rawPart &&
                        DirectJsonBlocks.CleanJsonPayload(rawPart.A2uiRaw) is { Length: > 0 } cleanedBlock)
                    {
                        candidates.Add(cleanedBlock);
                    }
                }
            }

            if (candidates.Count == 0 && DirectJsonBlocks.CleanJsonPayload(rawReply) is { Length: > 0 } fallbackCleaned)
            {
                candidates.Add(fallbackCleaned);
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            string? target = null;
            if (candidates.Count > 1)
            {
                var marker = $"Invalid JSON at {pos}:";
                foreach (var candidate in candidates)
                {
                    try
                    {
                        DirectJsonBlocks.ParseBlockMessages(candidate);
                    }
                    catch (A2uiCompilationParseError ex) when (ex.Message.Contains(marker, StringComparison.Ordinal))
                    {
                        target = candidate;
                        break;
                    }
                    catch
                    {
                        // Ignore non-matching blocks while searching for the exact failing block.
                    }
                }
            }

            target ??= candidates.FirstOrDefault(c => pos <= c.Length) ?? candidates[0];

            var idx = Math.Clamp(pos, 0, target.Length);
            var line = 1;
            var col = 1;
            for (var i = 0; i < idx; i++)
            {
                if (target[i] == '\n')
                {
                    line++;
                    col = 1;
                }
                else if (target[i] != '\r')
                {
                    col++;
                }
            }

            const int Window = 60;
            var beforeStart = Math.Max(0, idx - Window);
            var afterEnd = Math.Min(target.Length, idx + Window);
            var before = target[beforeStart..idx];
            var after = target[idx..afterEnd];

            return $"Location: line {line}, column {col} around offset {pos}:\n" +
                   $"{before} <-- [ERROR HERE] {after}\n" +
                   "Ensure valid JSON with no comments (// or /* */), commas between every array element and property, and escaped \\n, \\\", and \\\\ inside strings.";
        }
        catch
        {
            return null;
        }
    }

    private static bool ContainsComponents(IEnumerable<JsonObject> messages)
    {
        foreach (var msg in messages)
        {
            if (msg["createSurface"]?["components"] is JsonArray createComps && createComps.Count > 0)
            {
                return true;
            }

            if (msg["updateComponents"]?["components"] is JsonArray updateComps && updateComps.Count > 0)
            {
                return true;
            }

            if (msg["surfaceUpdate"]?["components"] is JsonArray v08Comps && v08Comps.Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static List<AIContent> ExtractNonTextContents(ChatResponseUpdate update)
    {
        var nonText = new List<AIContent>();
        foreach (var content in update.Contents)
        {
            if (content is not TextContent)
            {
                nonText.Add(content);
            }
        }

        return nonText;
    }

    private static ChatResponseUpdate CloneUpdateWithContents(ChatResponseUpdate source, List<AIContent> contents) =>
        new()
        {
            Role = source.Role ?? ChatRole.Assistant,
            AuthorName = source.AuthorName,
            ResponseId = source.ResponseId,
            MessageId = source.MessageId,
            ConversationId = source.ConversationId,
            ModelId = source.ModelId,
            CreatedAt = source.CreatedAt,
            FinishReason = source.FinishReason,
            Contents = contents,
            AdditionalProperties = source.AdditionalProperties,
        };

    private static ChatResponseUpdate CreateContentUpdate(AIContent content) =>
        new()
        {
            Role = ChatRole.Assistant,
            Contents = [content],
        };

    private static ChatMessage CloneMessage(ChatMessage source)
    {
        var clone = new ChatMessage(source.Role, source.Contents.ToList())
        {
            AuthorName = source.AuthorName,
            MessageId = source.MessageId,
            AdditionalProperties = source.AdditionalProperties,
        };
        return clone;
    }

    private sealed class AttemptState
    {
        public bool Succeeded { get; set; }
        public bool PassthroughToolCall { get; set; }
        public string RawReply { get; set; } = string.Empty;
        public List<JsonObject> ParsedMessages { get; set; } = [];
        public long? FirstTokenMs { get; set; }
        public string? ErrorMessage { get; set; }
        public Exception? InnerException { get; set; }
    }
}
