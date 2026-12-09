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
using Surfacekraft.A2ui.AgentSdk.Utils;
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

        var resolved = ResolveRequestOptions(options);
        var originalMessages = messages.ToList();
        var stopwatch = Stopwatch.StartNew();
        var startTimestamp = Stopwatch.GetTimestamp();

        using var activity = StartChatActivity(resolved);

        var runState = new StreamingRunState(resolved.RequestedFormat);

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var initialContext = new A2uiRequestContext(
                    resolved.SurfaceId,
                    runState.ActiveFormat,
                    resolved.Capabilities,
                    resolved.RendererState,
                    Attempt: 1,
                    IsFallback: runState.UsedFallback,
                    ChatOptions: options);

                var processor = CreateProcessor(initialContext);
                var (conversation, forwardOptions) = PrepareConversation(
                    originalMessages,
                    options,
                    processor,
                    initialContext,
                    resolved.InjectPromptSnippet,
                    resolved.SystemPromptBuilder,
                    resolved.AttemptMessagesTransformer);

                var formatSucceeded = false;
                var formatInnerException = false;

                for (var attempt = 1; attempt <= 1 + resolved.MaxRetries; attempt++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    runState.TotalAttempts++;

                    var attemptContext = initialContext with { Attempt = attempt };

                    if (resolved.EmitLifecycleEvents)
                    {
                        yield return CreateContentUpdate(new A2uiLifecycleContent(
                            A2uiLifecycleStage.AttemptStarted,
                            runState.ActiveFormat,
                            resolved.SurfaceId,
                            attempt,
                            runState.UsedFallback));
                    }

                    var attemptState = new AttemptState();
                    var attemptInput = new StreamingAttemptInput(
                        processor,
                        attemptContext,
                        conversation,
                        forwardOptions,
                        stopwatch,
                        resolved,
                        attemptState);

                    await foreach (var update in StreamSingleAttemptAsync(attemptInput, cancellationToken).ConfigureAwait(false))
                    {
                        yield return update;
                    }

                    runState.OverallFirstTokenMs ??= attemptState.FirstTokenMs;
                    runState.LastRawReply = attemptState.RawReply;

                    if (attemptState.PassthroughToolCall)
                    {
                        runState.PassthroughToolCall = true;
                        runState.Succeeded = true;
                        formatSucceeded = true;
                        break;
                    }

                    if (attemptState.Succeeded)
                    {
                        runState.Succeeded = true;
                        formatSucceeded = true;
                        runState.FinalMessages = attemptState.ParsedMessages;
                        break;
                    }

                    runState.LastError = attemptState.ErrorMessage ?? "The reply did not compile.";

                    if (attemptState.InnerException is not null)
                    {
                        formatInnerException = true;
                        break;
                    }

                    if (attempt <= resolved.MaxRetries)
                    {
                        var retryUpdate = PrepareRetryAttempt(
                            resolved,
                            runState,
                            processor,
                            conversation,
                            attempt,
                            attemptState.RawReply);

                        if (retryUpdate is not null)
                        {
                            yield return retryUpdate;
                        }
                    }
                }

                if (formatSucceeded || formatInnerException)
                {
                    break;
                }

                if (runState.ActiveFormat == A2uiInferenceFormat.Express && resolved.EnableFallback)
                {
                    var fallbackUpdate = TransitionToDirectJsonFallback(resolved, runState);
                    if (fallbackUpdate is not null)
                    {
                        yield return fallbackUpdate;
                    }

                    continue;
                }

                break;
            }
        }
        finally
        {
            if (cancellationToken.IsCancellationRequested && !runState.Succeeded)
            {
                RecordCancelledOutcome(activity, resolved, runState, startTimestamp);
            }
        }

        if (runState.PassthroughToolCall)
        {
            yield break;
        }

        var chatResult = FinalizeRunAndRecordTelemetry(activity, resolved, runState, stopwatch, startTimestamp);

        if (resolved.EmitLifecycleEvents)
        {
            yield return CreateContentUpdate(new A2uiLifecycleContent(
                chatResult.Succeeded ? A2uiLifecycleStage.Completed : A2uiLifecycleStage.Failed,
                runState.ActiveFormat,
                resolved.SurfaceId,
                runState.TotalAttempts,
                runState.UsedFallback,
                errorMessage: chatResult.ErrorMessage,
                firstTokenMs: runState.OverallFirstTokenMs));
        }

        var resultUpdate = CreateContentUpdate(new A2uiResultContent(chatResult));
        resultUpdate.AdditionalProperties ??= new AdditionalPropertiesDictionary();
        resultUpdate.AdditionalProperties[A2uiChatProperties.ResultKey] = chatResult;
        yield return resultUpdate;
    }

    private ResolvedRequestOptions ResolveRequestOptions(ChatOptions? options)
    {
        options.TryGetA2uiOptions(out var requestOptions);

        var surfaceId = !string.IsNullOrWhiteSpace(requestOptions?.SurfaceId)
            ? requestOptions.SurfaceId!
            : !string.IsNullOrWhiteSpace(_options.DefaultSurfaceId)
                ? _options.DefaultSurfaceId!
                : _options.SurfaceIdGenerator();

        var maxRetries = requestOptions?.MaxCompileRetries ?? _options.MaxCompileRetries;
        if (maxRetries < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), maxRetries, "MaxCompileRetries cannot be negative.");
        }

        return new ResolvedRequestOptions(
            SurfaceId: surfaceId,
            RequestedFormat: requestOptions?.Format ?? _options.DefaultFormat,
            MaxRetries: maxRetries,
            EnableFallback: requestOptions?.EnableExpressToDirectJsonFallback ?? _options.EnableExpressToDirectJsonFallback,
            RequireComponents: requestOptions?.RequireComponents ?? _options.RequireComponents,
            InjectPromptSnippet: requestOptions?.InjectPromptSnippet ?? _options.InjectPromptSnippet,
            EmitRawTextDeltas: requestOptions?.EmitRawTextDeltas ?? _options.EmitRawTextDeltas,
            EmitLifecycleEvents: requestOptions?.EmitLifecycleEvents ?? _options.EmitLifecycleEvents,
            SystemPromptBuilder: requestOptions?.SystemPromptBuilder ?? _options.SystemPromptBuilder,
            AttemptMessagesTransformer: requestOptions?.AttemptMessagesTransformer ?? _options.AttemptMessagesTransformer,
            Capabilities: requestOptions?.RendererCapabilities ?? _options.DefaultRendererCapabilities,
            RendererState: requestOptions?.RendererState);
    }

    private Activity? StartChatActivity(ResolvedRequestOptions resolved)
    {
        var activity = A2uiChatDiagnostics.ActivitySource.StartActivity("a2ui.chat");
        activity?.SetTag("a2ui.surface_id", resolved.SurfaceId);
        activity?.SetTag("a2ui.requested_format", resolved.RequestedFormat.ToDiagnosticName());
        activity?.SetTag("a2ui.max_retries", resolved.MaxRetries);
        activity?.SetTag("a2ui.fallback_enabled", resolved.EnableFallback);

        A2uiChatDiagnostics.ChatStarted(
            _logger,
            resolved.SurfaceId,
            resolved.RequestedFormat.ToDiagnosticName(),
            resolved.MaxRetries,
            resolved.EnableFallback);

        return activity;
    }

    private ChatResponseUpdate? PrepareRetryAttempt(
        ResolvedRequestOptions resolved,
        StreamingRunState runState,
        A2uiRequestProcessor processor,
        List<ChatMessage> conversation,
        int failedAttempt,
        string rawReply)
    {
        runState.RetryCount++;
        var formatName = runState.ActiveFormat.ToDiagnosticName();
        A2uiChatDiagnostics.ChatRetries.Add(
            1,
            new KeyValuePair<string, object?>("a2ui.format", formatName));
        A2uiChatDiagnostics.ChatRetrying(
            _logger,
            formatName,
            failedAttempt,
            resolved.SurfaceId,
            runState.LastError!);

        var retryPrompt = BuildRetryPrompt(
            new A2uiRetryPromptContext(
                runState.ActiveFormat,
                resolved.SurfaceId,
                runState.LastError!,
                rawReply,
                FailedAttempt: failedAttempt,
                NextAttempt: failedAttempt + 1),
            processor);

        conversation.Add(new ChatMessage(ChatRole.Assistant, rawReply));
        conversation.Add(new ChatMessage(ChatRole.User, retryPrompt));

        return resolved.EmitLifecycleEvents
            ? CreateContentUpdate(new A2uiLifecycleContent(
                A2uiLifecycleStage.ValidationFailed,
                runState.ActiveFormat,
                resolved.SurfaceId,
                failedAttempt,
                runState.UsedFallback,
                errorMessage: runState.LastError,
                willRetry: true))
            : null;
    }

    private ChatResponseUpdate? TransitionToDirectJsonFallback(
        ResolvedRequestOptions resolved,
        StreamingRunState runState)
    {
        var previousFormat = runState.ActiveFormat;
        runState.UsedFallback = true;
        runState.ExpressFallbackError = runState.LastError;

        A2uiChatDiagnostics.ChatFallbacks.Add(
            1,
            new KeyValuePair<string, object?>("a2ui.from", "express"),
            new KeyValuePair<string, object?>("a2ui.to", "direct_json"));
        A2uiChatDiagnostics.ChatFallingBack(
            _logger,
            resolved.SurfaceId,
            runState.LastError ?? "Unknown compilation error");

        var lifecycleUpdate = resolved.EmitLifecycleEvents
            ? CreateContentUpdate(new A2uiLifecycleContent(
                A2uiLifecycleStage.FallbackToDirectJson,
                previousFormat,
                resolved.SurfaceId,
                runState.TotalAttempts,
                isFallback: false,
                errorMessage: runState.LastError,
                willRetry: true))
            : null;

        runState.ActiveFormat = A2uiInferenceFormat.DirectJson;
        return lifecycleUpdate;
    }

    private void RecordCancelledOutcome(
        Activity? activity,
        ResolvedRequestOptions resolved,
        StreamingRunState runState,
        long startTimestamp)
    {
        var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        RecordOutcomeTelemetry(activity, runState, "cancelled", elapsedMs, includeCompletionTags: false);
        A2uiChatDiagnostics.ChatCancelled(
            _logger,
            resolved.SurfaceId,
            runState.ActiveFormat.ToDiagnosticName(),
            runState.TotalAttempts);
    }

    private A2uiChatResult FinalizeRunAndRecordTelemetry(
        Activity? activity,
        ResolvedRequestOptions resolved,
        StreamingRunState runState,
        Stopwatch stopwatch,
        long startTimestamp)
    {
        var totalElapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        var chatResult = new A2uiChatResult
        {
            Succeeded = runState.Succeeded,
            SurfaceId = resolved.SurfaceId,
            RequestedFormat = resolved.RequestedFormat,
            Format = runState.ActiveFormat,
            Messages = runState.FinalMessages,
            RawReply = runState.LastRawReply,
            ErrorMessage = runState.Succeeded ? null : (runState.LastError ?? "Could not compose a valid A2UI surface."),
            Attempts = runState.TotalAttempts,
            RetryCount = runState.RetryCount,
            UsedFallback = runState.UsedFallback,
            FirstTokenMs = runState.OverallFirstTokenMs,
            TotalMs = stopwatch.ElapsedMilliseconds,
        };

        var resultTag = runState.Succeeded ? "ok" : "error";
        RecordOutcomeTelemetry(activity, runState, resultTag, totalElapsedMs, includeCompletionTags: true);

        if (!runState.Succeeded)
        {
            A2uiChatDiagnostics.RecordError(activity, chatResult.ErrorMessage!);
            A2uiChatDiagnostics.ChatFailed(
                _logger,
                resolved.SurfaceId,
                runState.ActiveFormat.ToDiagnosticName(),
                runState.TotalAttempts,
                runState.UsedFallback,
                chatResult.ErrorMessage!);
        }
        else
        {
            A2uiChatDiagnostics.ChatCompleted(
                _logger,
                resolved.SurfaceId,
                runState.ActiveFormat.ToDiagnosticName(),
                runState.TotalAttempts,
                runState.UsedFallback,
                runState.FinalMessages.Count,
                totalElapsedMs);
        }

        return chatResult;
    }

    private static void RecordOutcomeTelemetry(
        Activity? activity,
        StreamingRunState runState,
        string resultTag,
        double elapsedMs,
        bool includeCompletionTags)
    {
        var formatName = runState.ActiveFormat.ToDiagnosticName();
        activity?.SetTag("a2ui.format", formatName);
        activity?.SetTag("a2ui.attempts", runState.TotalAttempts);
        if (includeCompletionTags)
        {
            activity?.SetTag("a2ui.retries", runState.RetryCount);
        }

        activity?.SetTag("a2ui.fallback", runState.UsedFallback);
        if (runState.UsedFallback && !string.IsNullOrEmpty(runState.ExpressFallbackError))
        {
            activity?.SetTag("a2ui.fallback_reason", runState.ExpressFallbackError);
        }

        if (includeCompletionTags)
        {
            activity?.SetTag("a2ui.messages.count", runState.FinalMessages.Count);
        }

        activity?.SetTag("a2ui.result", resultTag);

        A2uiChatDiagnostics.ChatDurationMs.Record(
            elapsedMs,
            new KeyValuePair<string, object?>("a2ui.format", formatName),
            new KeyValuePair<string, object?>("a2ui.result", resultTag));
        A2uiChatDiagnostics.ChatRequests.Add(
            1,
            new KeyValuePair<string, object?>("a2ui.format", formatName),
            new KeyValuePair<string, object?>("a2ui.fallback", runState.UsedFallback),
            new KeyValuePair<string, object?>("a2ui.result", resultTag));
    }

    private async IAsyncEnumerable<ChatResponseUpdate> StreamSingleAttemptAsync(
        StreamingAttemptInput input,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var rawText = new StringBuilder();
        var parsedMessages = new List<JsonObject>();
        string? streamError = null;
        long? firstTokenMs = null;
        var sawToolCall = false;

        var sdkStream = input.Processor.OpenStream(
            wrapped: _options.Wrapped,
            state: input.Context.RendererState,
            afterRejectedBlock: _options.AfterRejectedBlock);
        using var sdkStreamScope = sdkStream as IDisposable;

        var enumerator = InnerClient
            .GetStreamingResponseAsync(input.Conversation, input.ForwardOptions, cancellationToken)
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
                    RecordInnerStreamError(input, ex, rawText, firstTokenMs);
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
                    firstTokenMs = input.Stopwatch.ElapsedMilliseconds;
                    if (input.Options.EmitLifecycleEvents)
                    {
                        yield return CreateContentUpdate(new A2uiLifecycleContent(
                            A2uiLifecycleStage.FirstToken,
                            input.Context.Format,
                            input.Context.SurfaceId,
                            input.Context.Attempt,
                            input.Context.IsFallback,
                            firstTokenMs: firstTokenMs));
                    }
                }

                rawText.Append(delta);

                if (input.Options.EmitRawTextDeltas)
                {
                    yield return CreateContentUpdate(new A2uiRawDeltaContent(
                        delta,
                        input.Context.Format,
                        input.Context.SurfaceId,
                        input.Context.Attempt,
                        input.Context.IsFallback));
                }

                if (streamError is null)
                {
                    var readyParts = TryReadStreamParts(() => sdkStream.Feed(delta), ref streamError);
                    foreach (var partUpdate in ConsumeStreamParts(readyParts, input.Processor, input.Context, parsedMessages, ref streamError))
                    {
                        yield return partUpdate;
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
            input.State.PassthroughToolCall = true;
            input.State.Succeeded = true;
            input.State.FirstTokenMs = firstTokenMs;
            yield break;
        }

        if (streamError is null)
        {
            var finalParts = TryReadStreamParts(sdkStream.Close, ref streamError);
            foreach (var partUpdate in ConsumeStreamParts(finalParts, input.Processor, input.Context, parsedMessages, ref streamError))
            {
                yield return partUpdate;
            }
        }

        FinalizeAttemptState(input, rawText.ToString(), parsedMessages, firstTokenMs, streamError);
    }

    private void RecordInnerStreamError(
        StreamingAttemptInput input,
        Exception ex,
        StringBuilder rawText,
        long? firstTokenMs)
    {
        A2uiChatDiagnostics.InnerStreamError(
            _logger,
            ex,
            input.Context.Format.ToDiagnosticName(),
            input.Context.Attempt,
            input.Context.SurfaceId);
        input.State.InnerException = ex;
        input.State.ErrorMessage = $"Model error: {ex.Message}";
        input.State.RawReply = rawText.ToString();
        input.State.FirstTokenMs = firstTokenMs;
    }

    private static IReadOnlyList<StreamPart> TryReadStreamParts(
        Func<IReadOnlyList<StreamPart>> readParts,
        ref string? streamError)
    {
        try
        {
            return readParts();
        }
        catch (Exception ex)
        {
            streamError = ex.Message;
            return [];
        }
    }

    private List<ChatResponseUpdate> ConsumeStreamParts(
        IReadOnlyList<StreamPart> parts,
        A2uiRequestProcessor processor,
        A2uiRequestContext context,
        List<JsonObject> parsedMessages,
        ref string? streamError)
    {
        var updates = new List<ChatResponseUpdate>(parts.Count);
        foreach (var part in parts)
        {
            if (part is ErrorPart errPart)
            {
                streamError = errPart.Error.Message;
            }
            else if (part is TextPart textPart && !string.IsNullOrEmpty(textPart.Text))
            {
                updates.Add(new ChatResponseUpdate(ChatRole.Assistant, textPart.Text));
            }
            else if (part is A2uiPart a2uiPart && a2uiPart.A2ui.Count > 0)
            {
                var processedOps = PostProcessMessages(a2uiPart.A2ui, processor, context);
                parsedMessages.AddRange(processedOps);
                updates.Add(CreateContentUpdate(new A2uiMessagesContent(
                    processedOps,
                    context.Format,
                    context.SurfaceId,
                    context.Attempt,
                    context.IsFallback,
                    rawMessages: a2uiPart.A2ui)));
            }
        }

        return updates;
    }

    private void FinalizeAttemptState(
        StreamingAttemptInput input,
        string fullText,
        List<JsonObject> parsedMessages,
        long? firstTokenMs,
        string? streamError)
    {
        // When streaming reported an error, re-parse the full reply to obtain exact line/column diagnostics.
        if (streamError is not null)
        {
            streamError = RefineStreamError(input.Processor, input.Context, fullText, streamError);
        }

        input.State.RawReply = fullText;
        input.State.FirstTokenMs = firstTokenMs;

        if (streamError is not null)
        {
            input.State.ErrorMessage = streamError;
            return;
        }

        if (input.Options.RequireComponents && !ContainsComponents(parsedMessages))
        {
            input.State.ErrorMessage =
                $"The reply contained no valid {input.Context.Format.ExpectedBlockTag()} block with components.";
            return;
        }

        input.State.ParsedMessages = parsedMessages;
        input.State.Succeeded = true;
    }

    private string RefineStreamError(
        A2uiRequestProcessor processor,
        A2uiRequestContext context,
        string fullText,
        string currentError)
    {
        try
        {
            processor.ParseResponse(fullText, wrapped: _options.Wrapped, state: context.RendererState);
            return currentError;
        }
        catch (A2uiError parseErr)
        {
            return parseErr.Message;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    private sealed record ResolvedRequestOptions(
        string SurfaceId,
        A2uiInferenceFormat RequestedFormat,
        int MaxRetries,
        bool EnableFallback,
        bool RequireComponents,
        bool InjectPromptSnippet,
        bool EmitRawTextDeltas,
        bool EmitLifecycleEvents,
        Func<A2uiPromptContext, string>? SystemPromptBuilder,
        Func<IReadOnlyList<ChatMessage>, A2uiRequestContext, IReadOnlyList<ChatMessage>>? AttemptMessagesTransformer,
        JsonNode? Capabilities,
        RendererState? RendererState);

    private sealed record StreamingAttemptInput(
        A2uiRequestProcessor Processor,
        A2uiRequestContext Context,
        IReadOnlyList<ChatMessage> Conversation,
        ChatOptions? ForwardOptions,
        Stopwatch Stopwatch,
        ResolvedRequestOptions Options,
        AttemptState State);

    private sealed class StreamingRunState(A2uiInferenceFormat activeFormat)
    {
        public A2uiInferenceFormat ActiveFormat { get; set; } = activeFormat;
        public int TotalAttempts { get; set; }
        public int RetryCount { get; set; }
        public bool UsedFallback { get; set; }
        public string? ExpressFallbackError { get; set; }
        public long? OverallFirstTokenMs { get; set; }
        public string? LastError { get; set; }
        public string LastRawReply { get; set; } = string.Empty;
        public IReadOnlyList<JsonObject> FinalMessages { get; set; } = [];
        public bool Succeeded { get; set; }
        public bool PassthroughToolCall { get; set; }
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
