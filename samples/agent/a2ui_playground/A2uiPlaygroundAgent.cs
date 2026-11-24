using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.Exceptions;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Processor;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace A2uiPlayground.Sample;

/// <summary>
/// Microsoft Agent Framework <see cref="AIAgent"/> hosted via <c>MapAGUIServer</c> that powers
/// CopilotKit's unmodified A2UI Playground using <see cref="A2UI.AgentSdk"/> for both Express
/// and DirectJson inference formats.
/// </summary>
public sealed partial class A2uiPlaygroundAgent : DelegatingAIAgent
{
    private const int MaxHistoryMessages = 16;
    private const int MaxPromptChars = 8_000;

    private readonly IChatClient _chatClient;
    private readonly CatalogService _catalogService;
    private readonly PlaygroundOptions _options;
    private readonly ActiveRunRegistry _runRegistry;
    private readonly ILogger<A2uiPlaygroundAgent> _logger;

    public A2uiPlaygroundAgent(
        IChatClient chatClient,
        CatalogService catalogService,
        PlaygroundOptions options,
        ActiveRunRegistry runRegistry,
        ILogger<A2uiPlaygroundAgent> logger)
        : base(new ChatClientAgent(chatClient, name: "default", description: "A2UI Playground .NET Agent"))
    {
        _chatClient = chatClient;
        _catalogService = catalogService;
        _options = options;
        _runRegistry = runRegistry;
        _logger = logger;
    }

    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var updates = new List<AgentResponseUpdate>();
        await foreach (var update in RunCoreStreamingAsync(messages, session, options, cancellationToken))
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
        if (options is ChatClientAgentRunOptions { ChatOptions: { } chatOptions })
        {
            chatOptions.TryGetRunAgentInput(out runInput);
        }

        var threadId = runInput?.ThreadId ?? Guid.NewGuid().ToString("N");
        var runId = runInput?.RunId ?? Guid.NewGuid().ToString("N");
        using var runRegistration = _runRegistry.Register(threadId, runId, cancellationToken);
        var ct = runRegistration.Token;

        var forwarded = ParseForwardedProps(runInput?.ForwardedProperties);
        var requestedFormat = string.Equals(forwarded.Format, "json", StringComparison.OrdinalIgnoreCase)
            ? "json"
            : "express";
        var modelName = _options.EffectiveModelName;

        yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "run:start", new JsonObject
        {
            ["mode"] = forwarded.Mode,
            ["model"] = "gpt",
            ["router"] = modelName,
            ["composer"] = modelName,
            ["format"] = requestedFormat,
        });

        yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "route:decided", new JsonObject
        {
            ["tool"] = "generate_a2ui",
            ["kind"] = "dynamic",
        });

        var historyMessages = messages.ToList();
        var latestUserPrompt = ExtractLatestUserText(runInput, historyMessages);
        var priorSurface = FindTargetPriorSurface(runInput, forwarded.ActionSurfaceId, latestUserPrompt);
        var isUpdate = priorSurface is not null;
        var surfaceId = priorSurface?.SurfaceId ?? $"ui-{Guid.NewGuid().ToString("N")[..6]}";
        var conversationSummary = BuildConversationSummary(runInput, historyMessages);

        _logger.LogInformation(
            "Starting A2UI Playground run: thread={ThreadId}, surface={SurfaceId} ({Operation}), format={Format}, model={Model}",
            threadId,
            surfaceId,
            isUpdate ? "update" : "create",
            requestedFormat,
            modelName);

        var activeFormat = requestedFormat;
        var composeStopwatch = Stopwatch.StartNew();
        var surfaceCreated = false;
        var sentSnapshots = new Dictionary<string, string>(StringComparer.Ordinal);
        var painted = false;

        var outcome = new CompositionOutcome();
        await foreach (var ev in RunFormatWithRetryAsync(
            runStopwatch,
            composeStopwatch,
            surfaceId,
            activeFormat,
            latestUserPrompt,
            conversationSummary,
            priorSurface,
            progressive: !isUpdate,
            modelName,
            sentSnapshots,
            () => surfaceCreated,
            () => surfaceCreated = true,
            () => painted,
            () => painted = true,
            outcome,
            ct))
        {
            yield return ev;
        }

        // Express -> DirectJson fallback if Express failed even after retry
        if (!outcome.Succeeded && activeFormat == "express" && !ct.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Express failed twice for surface {SurfaceId}; falling back to DirectJson: {Error}",
                surfaceId,
                outcome.ErrorMessage ?? "Unknown compilation error");

            yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "validate", new JsonObject
            {
                ["ok"] = false,
                ["errors"] = new JsonArray(
                    $"Express did not compile again: {outcome.ErrorMessage ?? "Unknown compilation error"}",
                    "Writing the surface as JSON instead."),
                ["components"] = 0,
                ["retry"] = true,
            });

            activeFormat = "json";
            outcome = new CompositionOutcome();
            await foreach (var ev in RunFormatWithRetryAsync(
                runStopwatch,
                composeStopwatch,
                surfaceId,
                activeFormat,
                latestUserPrompt,
                conversationSummary,
                priorSurface,
                progressive: !isUpdate && !surfaceCreated,
                modelName,
                sentSnapshots,
                () => surfaceCreated,
                () => surfaceCreated = true,
                () => painted,
                () => painted = true,
                outcome,
                ct))
            {
                yield return ev;
            }
        }

        if (ct.IsCancellationRequested)
        {
            _logger.LogInformation("Cancelled A2UI Playground run: thread={ThreadId}, surface={SurfaceId}", threadId, surfaceId);
            yield break;
        }

        if (!outcome.Succeeded)
        {
            var errMsg = outcome.ErrorMessage ?? "Could not compose a valid A2UI surface.";
            _logger.LogWarning(
                "A2UI Playground run failed: thread={ThreadId}, surface={SurfaceId}, format={Format}, error={Error}",
                threadId,
                surfaceId,
                activeFormat,
                errMsg);
            yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "error", new JsonObject
            {
                ["message"] = errMsg,
                ["detail"] = errMsg,
                ["failed"] = true,
            });
            yield return A2uiSurfaceEmitter.Text($"Sorry, I couldn't build that UI: {errMsg}");
            yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "done");
            yield break;
        }

        var finalComponents = outcome.Components;
        var finalData = outcome.DataModel;

        if (!surfaceCreated && !isUpdate)
        {
            yield return A2uiSurfaceEmitter.CreateSurface(surfaceId, _catalogService.CatalogId);
            surfaceCreated = true;
        }
        else if (isUpdate)
        {
            yield return A2uiSurfaceEmitter.ReopenSurface(surfaceId);
        }

        if (finalData.Count > 0)
        {
            yield return A2uiSurfaceEmitter.UpdateDataModel(surfaceId, finalData);
        }

        if (finalComponents.Count > 0)
        {
            if (isUpdate)
            {
                yield return A2uiSurfaceEmitter.UpsertComponents(surfaceId, finalComponents);
            }
            else
            {
                var changed = FilterChangedNodes(finalComponents, sentSnapshots);
                if (changed.Count > 0)
                {
                    yield return A2uiSurfaceEmitter.UpsertComponents(surfaceId, changed);
                }
            }

            if (!painted)
            {
                painted = true;
                yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "paint", new JsonObject
                {
                    ["components"] = finalComponents.Count,
                    ["progressive"] = false,
                    ["updated"] = isUpdate,
                });
            }
        }

        yield return A2uiSurfaceEmitter.CloseSurface(surfaceId);

        yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "validate", new JsonObject
        {
            ["ok"] = true,
            ["errors"] = new JsonArray(),
            ["components"] = finalComponents.Count,
        });

        var stats = BuildFormatStats(
            surfaceId,
            activeFormat,
            modelName,
            outcome.RawReply,
            finalComponents,
            finalData,
            outcome.FirstTokenMs,
            composeStopwatch.ElapsedMilliseconds);

        _logger.LogInformation(
            "Completed A2UI Playground run: surface={SurfaceId}, format={Format}, components={ComponentCount}, expressChars={ExpressChars}, jsonChars={JsonChars}, firstTokenMs={FirstTokenMs}, totalMs={TotalMs}",
            surfaceId,
            activeFormat,
            finalComponents.Count,
            stats["expressChars"]?.GetValue<int>() ?? 0,
            stats["jsonChars"]?.GetValue<int>() ?? 0,
            outcome.FirstTokenMs ?? 0,
            composeStopwatch.ElapsedMilliseconds);

        yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "format:stats", stats);
        yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "done");
    }

    private async IAsyncEnumerable<AgentResponseUpdate> RunFormatWithRetryAsync(
        Stopwatch runStopwatch,
        Stopwatch composeStopwatch,
        string surfaceId,
        string format,
        string latestUserPrompt,
        string conversationSummary,
        PriorSurface? priorSurface,
        bool progressive,
        string modelName,
        Dictionary<string, string> sentSnapshots,
        Func<bool> isSurfaceCreated,
        Action markSurfaceCreated,
        Func<bool> isPainted,
        Action markPainted,
        CompositionOutcome outcome,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var processor = _catalogService.CreateProcessor(surfaceId, format);
        var systemPrompt = BuildSystemPrompt(processor.PromptSnippet, surfaceId, format);
        var userPrompt = BuildUserPrompt(latestUserPrompt, conversationSummary, priorSurface, format);

        yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "compose:start", new JsonObject
        {
            ["model"] = modelName,
            ["format"] = format,
        });

        var conversation = new List<ChatMessage>
        {
            new(ChatRole.System, systemPrompt),
            new(ChatRole.User, userPrompt),
        };

        var attempt1 = new SingleAttemptResult();
        await foreach (var ev in StreamSingleAttemptAsync(
            runStopwatch,
            composeStopwatch,
            processor,
            surfaceId,
            format,
            conversation,
            livePaint: progressive,
            sentSnapshots,
            isSurfaceCreated,
            markSurfaceCreated,
            isPainted,
            markPainted,
            attempt1,
            ct))
        {
            yield return ev;
        }

        if (ct.IsCancellationRequested)
        {
            yield break;
        }

        if (attempt1.Succeeded)
        {
            outcome.SetSuccess(attempt1.RawReply, attempt1.Components, attempt1.DataModel, attempt1.FirstTokenMs);
            yield break;
        }

        var firstError = attempt1.ErrorMessage ?? "The reply did not compile.";
        var formatLabel = format == "express" ? "Express" : "A2UI JSON";
        _logger.LogWarning(
            "Retrying A2UI {Format} composition for surface {SurfaceId} after compile error: {Error}",
            format,
            surfaceId,
            firstError);
        yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "validate", new JsonObject
        {
            ["ok"] = false,
            ["errors"] = new JsonArray($"{formatLabel} did not compile: {firstError}"),
            ["components"] = 0,
            ["retry"] = true,
        });

        var expectedTag = format == "express" ? "<a2ui>" : "<a2ui-json>";
        conversation.Add(new ChatMessage(ChatRole.Assistant, attempt1.RawReply));
        conversation.Add(new ChatMessage(
            ChatRole.User,
            $"That did not compile: {firstError}\nReply with the whole corrected {expectedTag} block."));

        var attempt2 = new SingleAttemptResult();
        await foreach (var ev in StreamSingleAttemptAsync(
            runStopwatch,
            composeStopwatch,
            processor,
            surfaceId,
            format,
            conversation,
            livePaint: false,
            sentSnapshots,
            isSurfaceCreated,
            markSurfaceCreated,
            isPainted,
            markPainted,
            attempt2,
            ct))
        {
            yield return ev;
        }

        if (attempt2.Succeeded)
        {
            outcome.SetSuccess(
                attempt2.RawReply,
                attempt2.Components,
                attempt2.DataModel,
                attempt1.FirstTokenMs ?? attempt2.FirstTokenMs);
        }
        else
        {
            outcome.ErrorMessage = attempt2.ErrorMessage ?? firstError;
        }
    }

    private async IAsyncEnumerable<AgentResponseUpdate> StreamSingleAttemptAsync(
        Stopwatch runStopwatch,
        Stopwatch composeStopwatch,
        A2uiRequestProcessor processor,
        string surfaceId,
        string format,
        IReadOnlyList<ChatMessage> conversation,
        bool livePaint,
        Dictionary<string, string> sentSnapshots,
        Func<bool> isSurfaceCreated,
        Action markSurfaceCreated,
        Func<bool> isPainted,
        Action markPainted,
        SingleAttemptResult result,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var rawText = new StringBuilder();
        var parsedMessages = new List<JsonObject>();
        var announcedExpressCount = 0;
        var announcedJsonComponentIds = new HashSet<string>(StringComparer.Ordinal);
        string? streamError = null;
        long? firstTokenMs = null;

        var sdkStream = processor.OpenStream(wrapped: true, afterRejectedBlock: "continue");
        using var sdkStreamScope = sdkStream as IDisposable;
        var enumerator = _chatClient.GetStreamingResponseAsync(conversation, options: null, ct)
            .GetAsyncEnumerator(ct);

        try
        {
            while (true)
            {
                bool hasNext;
                try
                {
                    hasNext = await enumerator.MoveNextAsync();
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    yield break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "LLM streaming error while composing {Format}", format);
                    result.ErrorMessage = $"Model error: {ex.Message}";
                    yield break;
                }

                if (!hasNext)
                {
                    break;
                }

                var delta = enumerator.Current.Text;
                if (string.IsNullOrEmpty(delta))
                {
                    continue;
                }

                if (firstTokenMs is null)
                {
                    firstTokenMs = composeStopwatch.ElapsedMilliseconds;
                    yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "compose:first-token");
                }

                rawText.Append(delta);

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
                        else if (part is TextPart textPart && !string.IsNullOrWhiteSpace(textPart.Text))
                        {
                            yield return A2uiSurfaceEmitter.Text(textPart.Text);
                        }
                        else if (part is A2uiPart a2uiPart && a2uiPart.A2ui.Count > 0)
                        {
                            var expandedOps = _catalogService.ExpandMacros(a2uiPart.A2ui, surfaceId);
                            parsedMessages.AddRange(expandedOps);
                            if (format == "json")
                            {
                                foreach (var lineEv in AnnounceJsonComponents(
                                    runStopwatch,
                                    a2uiPart.A2ui,
                                    announcedJsonComponentIds))
                                {
                                    yield return lineEv;
                                }
                            }

                            if (livePaint)
                            {
                                foreach (var paintEv in BuildProgressivePaintUpdates(
                                    runStopwatch,
                                    surfaceId,
                                    parsedMessages,
                                    sentSnapshots,
                                    isSurfaceCreated,
                                    markSurfaceCreated,
                                    isPainted,
                                    markPainted))
                                {
                                    yield return paintEv;
                                }
                            }
                        }
                    }
                }

                if (format == "express" && delta.Contains('\n'))
                {
                    var currentText = rawText.ToString();
                    if (currentText.Contains("<a2ui>", StringComparison.OrdinalIgnoreCase))
                    {
                        var stmts = SplitExpressStatements(currentText, withTail: false);
                        foreach (var ev in AnnounceExpressStatements(runStopwatch, stmts, ref announcedExpressCount))
                        {
                            yield return ev;
                        }
                    }
                }
            }
        }
        finally
        {
            await enumerator.DisposeAsync();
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
                else if (part is TextPart textPart && !string.IsNullOrWhiteSpace(textPart.Text))
                {
                    yield return A2uiSurfaceEmitter.Text(textPart.Text);
                }
                else if (part is A2uiPart a2uiPart && a2uiPart.A2ui.Count > 0)
                {
                    var expandedOps = _catalogService.ExpandMacros(a2uiPart.A2ui, surfaceId);
                    parsedMessages.AddRange(expandedOps);
                    if (format == "json")
                    {
                        foreach (var lineEv in AnnounceJsonComponents(
                            runStopwatch,
                            a2uiPart.A2ui,
                            announcedJsonComponentIds))
                        {
                            yield return lineEv;
                        }
                    }
                }
            }
        }

        var fullText = rawText.ToString();
        if (format == "express" && fullText.Contains("<a2ui>", StringComparison.OrdinalIgnoreCase))
        {
            var hasClose = fullText.Contains("</a2ui>", StringComparison.OrdinalIgnoreCase);
            var stmts = SplitExpressStatements(fullText, withTail: hasClose);
            foreach (var ev in AnnounceExpressStatements(runStopwatch, stmts, ref announcedExpressCount))
            {
                yield return ev;
            }
        }

        // When streaming reported an error, re-parse the full reply to get accurate line diagnostics.
        if (streamError is not null)
        {
            try
            {
                processor.ParseResponse(fullText);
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

        result.RawReply = fullText;
        result.FirstTokenMs = firstTokenMs;

        if (streamError is not null)
        {
            result.ErrorMessage = streamError;
            yield break;
        }

        var (components, dataModel) = ExtractSurfaceState(parsedMessages);
        if (components.Count == 0)
        {
            var expectedTag = format == "express" ? "<a2ui>" : "<a2ui-json>";
            result.ErrorMessage = $"The reply contained no valid {expectedTag} block with components.";
            yield break;
        }

        result.Components = components;
        result.DataModel = dataModel;
        result.Succeeded = true;
    }

    private IEnumerable<AgentResponseUpdate> BuildProgressivePaintUpdates(
        Stopwatch runStopwatch,
        string surfaceId,
        IReadOnlyList<JsonObject> parsedMessages,
        Dictionary<string, string> sentSnapshots,
        Func<bool> isSurfaceCreated,
        Action markSurfaceCreated,
        Func<bool> isPainted,
        Action markPainted)
    {
        var (components, _) = ExtractSurfaceState(parsedMessages);
        if (components.Count == 0)
        {
            yield break;
        }

        if (!isSurfaceCreated())
        {
            markSurfaceCreated();
            yield return A2uiSurfaceEmitter.CreateSurface(surfaceId, _catalogService.CatalogId);
        }

        var frame = new List<JsonObject>(components.Count + 4);
        frame.AddRange(components);
        foreach (var pendingId in _catalogService.GetPendingChildren(components))
        {
            frame.Add(new JsonObject
            {
                ["id"] = pendingId,
                ["component"] = "Blueprint",
                ["of"] = $"#{pendingId}",
                ["state"] = "pending",
            });
        }

        var changed = FilterChangedNodes(frame, sentSnapshots);
        if (changed.Count > 0)
        {
            yield return A2uiSurfaceEmitter.UpsertComponents(surfaceId, changed);
            if (!isPainted())
            {
                markPainted();
                yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "paint", new JsonObject
                {
                    ["components"] = frame.Count,
                    ["progressive"] = true,
                });
            }
        }
    }

    private static List<JsonObject> FilterChangedNodes(
        IReadOnlyList<JsonObject> nodes,
        Dictionary<string, string> sentSnapshots)
    {
        var changed = new List<JsonObject>();
        foreach (var node in nodes)
        {
            var id = node["id"]?.GetValue<string>();
            if (string.IsNullOrEmpty(id))
            {
                continue;
            }

            var serialized = node.ToJsonString();
            if (!sentSnapshots.TryGetValue(id, out var previous) || !string.Equals(previous, serialized, StringComparison.Ordinal))
            {
                sentSnapshots[id] = serialized;
                changed.Add(node);
            }
        }

        return changed;
    }

    private static List<AgentResponseUpdate> AnnounceExpressStatements(
        Stopwatch runStopwatch,
        IReadOnlyList<string> statements,
        ref int announcedCount)
    {
        var updates = new List<AgentResponseUpdate>();
        for (var i = announcedCount; i < statements.Count; i++)
        {
            var line = statements[i];
            var match = ExpressAssignmentRegex().Match(line);
            if (match.Success)
            {
                updates.Add(A2uiSurfaceEmitter.Pipeline(runStopwatch, "compose:component", new JsonObject
                {
                    ["id"] = match.Groups[1].Value,
                    ["component"] = match.Groups[2].Value,
                    ["n"] = statements.Count,
                    ["chars"] = line.Length,
                    ["line"] = line,
                    ["format"] = "express",
                }));
            }
            else
            {
                updates.Add(A2uiSurfaceEmitter.Pipeline(runStopwatch, "compose:line", new JsonObject
                {
                    ["line"] = line,
                    ["format"] = "express",
                }));
            }
        }

        announcedCount = statements.Count;
        return updates;
    }

    private static IEnumerable<AgentResponseUpdate> AnnounceJsonComponents(
        Stopwatch runStopwatch,
        IReadOnlyList<JsonObject> messages,
        HashSet<string> announcedIds)
    {
        foreach (var msg in messages)
        {
            var list = msg["createSurface"]?["components"] as JsonArray
                ?? msg["updateComponents"]?["components"] as JsonArray;
            if (list is null)
            {
                continue;
            }

            foreach (var item in list)
            {
                if (item is not JsonObject comp)
                {
                    continue;
                }

                var id = comp["id"]?.GetValue<string>();
                var type = comp["component"]?.GetValue<string>();
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(type) || !announcedIds.Add(id))
                {
                    continue;
                }

                var serialized = comp.ToJsonString();
                yield return A2uiSurfaceEmitter.Pipeline(runStopwatch, "compose:component", new JsonObject
                {
                    ["id"] = id,
                    ["component"] = type,
                    ["n"] = announcedIds.Count,
                    ["chars"] = serialized.Length,
                    ["line"] = serialized,
                    ["format"] = "json",
                });
            }
        }
    }

    private JsonObject BuildFormatStats(
        string surfaceId,
        string format,
        string modelName,
        string rawReply,
        IReadOnlyList<JsonObject> components,
        JsonObject dataModel,
        long? firstTokenMs,
        long composeMs)
    {
        var createPayload = new JsonObject
        {
            ["surfaceId"] = surfaceId,
            ["catalogId"] = _catalogService.CatalogId,
            ["components"] = new JsonArray(components.Select(c => c.DeepClone()).ToArray()),
        };
        if (dataModel.Count > 0)
        {
            createPayload["dataModel"] = dataModel.DeepClone();
        }

        var finalOps = new List<JsonObject>
        {
            new()
            {
                ["version"] = A2uiSurfaceEmitter.A2uiVersion,
                ["createSurface"] = createPayload,
            },
        };

        var jsonChars = new JsonArray(finalOps.Select(op => op.DeepClone()).ToArray()).ToJsonString().Length;
        int expressChars;
        try
        {
            expressChars = _catalogService.DecompileToExpress(finalOps).Express.Length;
        }
        catch
        {
            expressChars = rawReply.Length;
        }

        var stats = new JsonObject
        {
            ["format"] = format,
            ["model"] = modelName,
            ["outputChars"] = rawReply.Length,
            ["jsonChars"] = jsonChars,
            ["expressChars"] = expressChars,
            ["wireChars"] = jsonChars,
            ["firstTokenMs"] = firstTokenMs,
            ["composeMs"] = composeMs,
            ["macros"] = 0,
        };

        if (format == "express" && !string.IsNullOrWhiteSpace(rawReply))
        {
            stats["express"] = rawReply.Trim();
        }

        return stats;
    }

    private string BuildSystemPrompt(string sdkSnippet, string surfaceId, string format)
    {
        if (format == "json")
        {
            return $$"""
                You compose A2UI 1.0 surfaces for a chat app from the CopilotKit Playground catalog.
                Reply with exactly one <a2ui-json>...</a2ui-json> block and nothing else.

                WRITING ORDER & RULES
                - Use surfaceId "{{surfaceId}}" and catalogId "{{_catalogService.CatalogId}}".
                - Write a JSON array containing a `createSurface` message followed by `updateComponents` (and `updateDataModel` if needed).
                - Put the "root" component first, then each parent before its children in reading order so the surface paints progressively.
                - Put real values inline as literals. Use {"@path": "/form/x"} only for input values (seed them in dataModel) and inside templates.
                - Use ONLY components defined in the catalog below. Never invent component names or use em dashes.

                {{sdkSnippet}}
                """;
        }

        return $"""
            You compose A2UI surfaces for a chat app from the CopilotKit Playground catalog.
            Reply with exactly one <a2ui>...</a2ui> block and nothing else.

            WRITING ORDER
            - First line: root = ... . Then each parent before its children, in reading order: the surface paints line by line while you write.
            - One component per line, named by what it is (head, kpis, revenue_chart). Never nest a component call inside another; reference it by name.
            - Put real values inline as literals. Use $/path bindings only for input values (seed them with $/path = value lines at the end) and inside _template rows.
            - Leave out an optional argument you have no value for; never write null. After one you skip, name the rest (caption="...").
            - Use ONLY components defined in the catalog below. Never use em dashes.

            {sdkSnippet}
            """;
    }

    private static string BuildUserPrompt(
        string latestUserPrompt,
        string conversationSummary,
        PriorSurface? priorSurface,
        string format)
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
            var tag = format == "express" ? "<a2ui>" : "<a2ui-json>";
            sb.AppendLine();
            sb.AppendLine($"Existing surface to update in place (surfaceId: {priorSurface.SurfaceId}):");
            sb.AppendLine(priorJson.ToJsonString());
            sb.AppendLine();
            sb.AppendLine($"Write the whole updated surface as one {tag} block.");
        }

        return sb.ToString().Trim();
    }

    private sealed class CompositionOutcome
    {
        public bool Succeeded { get; private set; }
        public string RawReply { get; private set; } = string.Empty;
        public List<JsonObject> Components { get; private set; } = [];
        public JsonObject DataModel { get; private set; } = new();
        public long? FirstTokenMs { get; private set; }
        public string? ErrorMessage { get; set; }

        public void SetSuccess(string rawReply, List<JsonObject> components, JsonObject dataModel, long? firstTokenMs)
        {
            Succeeded = true;
            RawReply = rawReply;
            Components = components;
            DataModel = dataModel;
            FirstTokenMs = firstTokenMs;
        }
    }

    private sealed class SingleAttemptResult
    {
        public bool Succeeded { get; set; }
        public string RawReply { get; set; } = string.Empty;
        public List<JsonObject> Components { get; set; } = [];
        public JsonObject DataModel { get; set; } = new();
        public long? FirstTokenMs { get; set; }
        public string? ErrorMessage { get; set; }
    }

    internal sealed record ForwardedSettings(string Mode, string Format, string? ActionSurfaceId);

    internal sealed record PriorSurface(string SurfaceId, List<JsonObject> Components, JsonObject DataModel);

    internal static ForwardedSettings ParseForwardedProps(JsonElement? forwardedProps)
    {
        var mode = "auto";
        var format = "express";
        string? actionSurfaceId = null;

        if (forwardedProps is not { ValueKind: JsonValueKind.Object } root)
        {
            return new ForwardedSettings(mode, format, actionSurfaceId);
        }

        if (root.TryGetProperty("mode", out var modeProp) && modeProp.ValueKind == JsonValueKind.String)
        {
            var m = modeProp.GetString();
            if (m is "fixed" or "dynamic" or "auto")
            {
                mode = m;
            }
        }

        if (root.TryGetProperty("format", out var formatProp) && formatProp.ValueKind == JsonValueKind.String)
        {
            var f = formatProp.GetString();
            if (f is "json" or "express")
            {
                format = f;
            }
        }

        if (root.TryGetProperty("copilotkit", out var ck) &&
            ck.ValueKind == JsonValueKind.Object &&
            ck.TryGetProperty("ui", out var ui) &&
            ui.ValueKind == JsonValueKind.Object)
        {
            if (ui.TryGetProperty("action", out var action) &&
                action.ValueKind == JsonValueKind.Object &&
                action.TryGetProperty("surfaceId", out var sid) &&
                sid.ValueKind == JsonValueKind.String)
            {
                actionSurfaceId = sid.GetString();
            }
            else if (ui.TryGetProperty("surfaceId", out var directSid) &&
                     directSid.ValueKind == JsonValueKind.String)
            {
                actionSurfaceId = directSid.GetString();
            }
        }

        return new ForwardedSettings(mode, format, actionSurfaceId);
    }

    internal static string ExtractLatestUserText(RunAgentInput? runInput, IReadOnlyList<ChatMessage> fallbackMessages)
    {
        if (runInput?.Messages is { Count: > 0 })
        {
            for (var i = runInput.Messages.Count - 1; i >= 0; i--)
            {
                if (runInput.Messages[i] is AGUIUserMessage userMsg)
                {
                    var text = ExtractContentText(userMsg.Content);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        return Truncate(text, MaxPromptChars);
                    }
                }
            }
        }

        for (var i = fallbackMessages.Count - 1; i >= 0; i--)
        {
            if (fallbackMessages[i].Role == ChatRole.User && !string.IsNullOrWhiteSpace(fallbackMessages[i].Text))
            {
                return Truncate(fallbackMessages[i].Text, MaxPromptChars);
            }
        }

        return string.Empty;
    }

    internal static PriorSurface? FindTargetPriorSurface(
        RunAgentInput? runInput,
        string? actionSurfaceId,
        string latestUserPrompt)
    {
        if (runInput is null)
        {
            return null;
        }

        var surfaces = ExtractSurfacesFromHistory(runInput);
        if (surfaces.Count == 0)
        {
            return null;
        }

        // 1. Explicit action surfaceId from forwardedProps.copilotkit.ui
        if (!string.IsNullOrWhiteSpace(actionSurfaceId) &&
            surfaces.TryGetValue(actionSurfaceId, out var actionTarget))
        {
            return actionTarget;
        }

        // 2. AskModel hand-edited surface injected right before the latest user message
        if (HasRecentHandEditedSurfaceSeed(runInput, out var editedSurfaceId) &&
            surfaces.TryGetValue(editedSurfaceId, out var editedTarget))
        {
            return editedTarget;
        }

        // 3. User prompt explicitly mentions an existing surfaceId (e.g. A2UI surface action message)
        foreach (var (sid, surface) in surfaces)
        {
            if (latestUserPrompt.Contains(sid, StringComparison.Ordinal))
            {
                return surface;
            }
        }

        // 4. Heuristic follow-up edit of the most recent surface
        if (LooksLikeSurfaceEditRequest(latestUserPrompt))
        {
            return surfaces.Values.Last();
        }

        return null;
    }

    internal static Dictionary<string, PriorSurface> ExtractSurfacesFromHistory(RunAgentInput runInput)
    {
        var result = new Dictionary<string, PriorSurface>(StringComparer.Ordinal);

        if (runInput.Messages is { Count: > 0 } messages)
        {
            foreach (var msg in messages)
            {
                if (msg is AGUIActivityMessage activity &&
                    string.Equals(activity.ActivityType, A2uiSurfaceEmitter.GenerativeUiActivityType, StringComparison.Ordinal))
                {
                    var parsed = ParseActivitySurface(activity.Content);
                    if (parsed is not null)
                    {
                        result[parsed.SurfaceId] = parsed;
                    }
                }
                else if (msg is AGUIToolMessage tool)
                {
                    var text = ExtractContentText(tool.Content);
                    var parsed = ParseToolSurfaceResult(text);
                    if (parsed is not null)
                    {
                        result[parsed.SurfaceId] = parsed;
                    }
                }
            }
        }

        foreach (var (_, activityEl) in EnumerateStashedActivityMessages(runInput.ForwardedProperties))
        {
            if (activityEl.TryGetProperty("activityType", out var actType) &&
                actType.ValueKind == JsonValueKind.String &&
                string.Equals(actType.GetString(), A2uiSurfaceEmitter.GenerativeUiActivityType, StringComparison.Ordinal) &&
                activityEl.TryGetProperty("content", out var contentEl))
            {
                var parsed = ParseActivitySurface(contentEl);
                if (parsed is not null)
                {
                    result[parsed.SurfaceId] = parsed;
                }
            }
        }

        return result;
    }

    private static bool HasRecentHandEditedSurfaceSeed(RunAgentInput runInput, out string surfaceId)
    {
        surfaceId = string.Empty;

        if (runInput.Messages is { Count: > 0 } messages)
        {
            var seenLatestUser = false;
            for (var i = messages.Count - 1; i >= 0 && i >= messages.Count - 6; i--)
            {
                var m = messages[i];
                if (!seenLatestUser && m is AGUIUserMessage)
                {
                    seenLatestUser = true;
                    continue;
                }

                if (m is AGUIActivityMessage act &&
                    string.Equals(act.ActivityType, A2uiSurfaceEmitter.GenerativeUiActivityType, StringComparison.Ordinal) &&
                    act.Content.ValueKind == JsonValueKind.Object &&
                    act.Content.TryGetProperty("surfaceId", out var sidProp) &&
                    sidProp.ValueKind == JsonValueKind.String)
                {
                    var sid = sidProp.GetString();
                    if (!string.IsNullOrEmpty(sid) && sid.StartsWith("edited-", StringComparison.Ordinal))
                    {
                        surfaceId = sid;
                        return true;
                    }
                }

                if (m is AGUIToolMessage tool)
                {
                    var parsed = ParseToolSurfaceResult(ExtractContentText(tool.Content));
                    if (parsed is not null && parsed.SurfaceId.StartsWith("edited-", StringComparison.Ordinal))
                    {
                        surfaceId = parsed.SurfaceId;
                        return true;
                    }
                }
            }
        }

        var originalCount = GetOriginalMessageCount(runInput.ForwardedProperties);
        foreach (var (msgIndex, activityEl) in EnumerateStashedActivityMessages(runInput.ForwardedProperties).Reverse())
        {
            if (originalCount > 0 && msgIndex < originalCount - 6)
            {
                break;
            }

            if (activityEl.TryGetProperty("activityType", out var actType) &&
                actType.ValueKind == JsonValueKind.String &&
                string.Equals(actType.GetString(), A2uiSurfaceEmitter.GenerativeUiActivityType, StringComparison.Ordinal) &&
                activityEl.TryGetProperty("content", out var contentEl) &&
                contentEl.ValueKind == JsonValueKind.Object &&
                contentEl.TryGetProperty("surfaceId", out var sidProp) &&
                sidProp.ValueKind == JsonValueKind.String)
            {
                var sid = sidProp.GetString();
                if (!string.IsNullOrEmpty(sid) && sid.StartsWith("edited-", StringComparison.Ordinal))
                {
                    surfaceId = sid;
                    return true;
                }
            }
        }

        return false;
    }

    private static IEnumerable<(int MessageIndex, JsonElement Activity)> EnumerateStashedActivityMessages(
        JsonElement? forwardedProps)
    {
        if (forwardedProps is not { ValueKind: JsonValueKind.Object } root ||
            !root.TryGetProperty(AguiActivityMessageMiddleware.StashedActivitiesKey, out var arr) ||
            arr.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (var entry in arr.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object ||
                !entry.TryGetProperty("message", out var msgEl) ||
                msgEl.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var idx = entry.TryGetProperty("messageIndex", out var idxEl) && idxEl.TryGetInt32(out var parsedIdx)
                ? parsedIdx
                : -1;
            yield return (idx, msgEl);
        }
    }

    private static int GetOriginalMessageCount(JsonElement? forwardedProps)
    {
        if (forwardedProps is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty(AguiActivityMessageMiddleware.OriginalMessageCountKey, out var countEl) &&
            countEl.TryGetInt32(out var count))
        {
            return count;
        }

        return 0;
    }

    private static bool LooksLikeSurfaceEditRequest(string prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return false;
        }

        return EditIntentRegex().IsMatch(prompt);
    }

    private static PriorSurface? ParseActivitySurface(JsonElement content)
    {
        if (content.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!content.TryGetProperty("surfaceId", out var sidProp) || sidProp.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var surfaceId = sidProp.GetString();
        if (string.IsNullOrWhiteSpace(surfaceId))
        {
            return null;
        }

        if (!content.TryGetProperty("operations", out var opsProp) || opsProp.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var ops = new List<JsonObject>();
        foreach (var el in opsProp.EnumerateArray())
        {
            if (JsonNode.Parse(el.GetRawText()) is JsonObject opObj)
            {
                ops.Add(opObj);
            }
        }

        var (components, dataModel) = ExtractSurfaceState(ops);
        return components.Count > 0 ? new PriorSurface(surfaceId, components, dataModel) : null;
    }

    private static PriorSurface? ParseToolSurfaceResult(string content)
    {
        if (string.IsNullOrWhiteSpace(content) || !content.TrimStart().StartsWith('{'))
        {
            return null;
        }

        try
        {
            if (JsonNode.Parse(content) is not JsonObject root ||
                root["surface"] is not JsonObject surf ||
                surf["surfaceId"] is not JsonValue sidVal ||
                !sidVal.TryGetValue<string>(out var surfaceId) ||
                surf["components"] is not JsonArray compsArr)
            {
                return null;
            }

            var components = compsArr.OfType<JsonObject>().Select(c => (JsonObject)c.DeepClone()).ToList();
            var data = surf["data"] is JsonObject d ? (JsonObject)d.DeepClone() : new JsonObject();
            return new PriorSurface(surfaceId, components, data);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static (List<JsonObject> Components, JsonObject DataModel) ExtractSurfaceState(
        IEnumerable<JsonObject> messages)
    {
        var byId = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        var order = new List<string>();
        var data = new JsonObject();

        void AddComponents(JsonNode? listNode)
        {
            if (listNode is not JsonArray arr) return;
            foreach (var item in arr)
            {
                if (item is not JsonObject comp) continue;
                var id = comp["id"]?.GetValue<string>();
                if (string.IsNullOrEmpty(id)) continue;
                if (!byId.ContainsKey(id))
                {
                    order.Add(id);
                }

                byId[id] = (JsonObject)comp.DeepClone();
            }
        }

        foreach (var msg in messages)
        {
            if (msg["deleteSurface"] is JsonObject)
            {
                byId.Clear();
                order.Clear();
                data = new JsonObject();
                continue;
            }

            if (msg["createSurface"] is JsonObject create)
            {
                byId.Clear();
                order.Clear();
                AddComponents(create["components"]);
                data = create["dataModel"] is JsonObject dm
                    ? (JsonObject)dm.DeepClone()
                    : new JsonObject();
            }

            if (msg["updateComponents"] is JsonObject updateComps)
            {
                AddComponents(updateComps["components"]);
            }

            if (msg["updateDataModel"] is JsonObject updateData)
            {
                ApplyDataModelUpdate(data, updateData["path"]?.GetValue<string>() ?? "/", updateData["value"]);
            }
        }

        var ordered = order
            .Where(byId.ContainsKey)
            .Select(id => (JsonObject)byId[id].DeepClone())
            .ToList();
        return (ordered, data);
    }

    private static void ApplyDataModelUpdate(JsonObject root, string path, JsonNode? value)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal))
            .ToList();

        if (segments.Count == 0)
        {
            if (value is JsonObject obj)
            {
                foreach (var kv in obj)
                {
                    root[kv.Key] = kv.Value?.DeepClone();
                }
            }

            return;
        }

        var cursor = root;
        for (var i = 0; i < segments.Count - 1; i++)
        {
            var seg = segments[i];
            if (cursor[seg] is not JsonObject next)
            {
                next = new JsonObject();
                cursor[seg] = next;
            }

            cursor = next;
        }

        cursor[segments[^1]] = value?.DeepClone();
    }

    internal static List<string> SplitExpressStatements(string text, bool withTail = true)
    {
        var start = text.IndexOf("<a2ui>", StringComparison.OrdinalIgnoreCase);
        var body = start >= 0 ? text[(start + 6)..] : text;
        var closeIdx = body.IndexOf("</a2ui>", StringComparison.OrdinalIgnoreCase);
        if (closeIdx >= 0)
        {
            body = body[..closeIdx];
        }

        var statements = new List<string>();
        var depth = 0;
        string? quote = null;
        var from = 0;

        void Push(string slice)
        {
            var trimmed = slice.Trim();
            if (trimmed.Length > 0 && !trimmed.StartsWith('#'))
            {
                statements.Add(trimmed);
            }
        }

        for (var i = 0; i < body.Length; i++)
        {
            var ch = body[i];
            if (quote is not null)
            {
                if (ch == '\\')
                {
                    i++;
                }
                else if (body.AsSpan(i).StartsWith(quote, StringComparison.Ordinal))
                {
                    i += quote.Length - 1;
                    quote = null;
                }

                continue;
            }

            if (ch == '"')
            {
                quote = body.AsSpan(i).StartsWith("\"\"\"", StringComparison.Ordinal) ? "\"\"\"" : "\"";
                if (quote.Length == 3)
                {
                    i += 2;
                }
            }
            else if (ch is '(' or '[' or '{')
            {
                depth++;
            }
            else if (ch is ')' or ']' or '}')
            {
                depth = Math.Max(0, depth - 1);
            }
            else if (ch == '\n' && depth == 0)
            {
                Push(body[from..i]);
                from = i + 1;
            }
        }

        if (withTail)
        {
            Push(body[from..]);
        }

        return statements;
    }

    private static string BuildConversationSummary(RunAgentInput? runInput, IReadOnlyList<ChatMessage> fallback)
    {
        var lines = new List<string>();
        if (runInput?.Messages is { Count: > 0 } aguiMessages)
        {
            var slice = aguiMessages.Skip(Math.Max(0, aguiMessages.Count - MaxHistoryMessages));
            foreach (var msg in slice)
            {
                switch (msg)
                {
                    case AGUIUserMessage u:
                        var uText = Truncate(ExtractContentText(u.Content), MaxPromptChars);
                        if (!string.IsNullOrWhiteSpace(uText)) lines.Add($"user: {uText}");
                        break;
                    case AGUIAssistantMessage a when !string.IsNullOrWhiteSpace(a.Content):
                        lines.Add($"assistant: {Truncate(a.Content, 1200)}");
                        break;
                    case AGUIActivityMessage act when act.ActivityType == A2uiSurfaceEmitter.GenerativeUiActivityType:
                        if (act.Content.ValueKind == JsonValueKind.Object &&
                            act.Content.TryGetProperty("surfaceId", out var sid))
                        {
                            lines.Add($"assistant: [Rendered surface \"{sid.GetString()}\"]");
                        }
                        break;
                }
            }
        }
        else
        {
            foreach (var m in fallback.TakeLast(8))
            {
                if (!string.IsNullOrWhiteSpace(m.Text))
                {
                    lines.Add($"{m.Role.Value}: {Truncate(m.Text, MaxPromptChars)}");
                }
            }
        }

        return string.Join("\n", lines.TakeLast(8));
    }

    private static string ExtractContentText(AGUIContent content)
    {
        if (content.Value is null)
        {
            return string.Empty;
        }

        if (content.IsText)
        {
            return content.Value.ToString() ?? string.Empty;
        }

        return content.ToString() ?? string.Empty;
    }

    private static string Truncate(string text, int maxLen) =>
        text.Length <= maxLen ? text : text[..maxLen];

    [GeneratedRegex(@"^\s*([A-Za-z_]\w*)\s*=\s*([A-Z]\w*)\(")]
    private static partial Regex ExpressAssignmentRegex();

    [GeneratedRegex(@"\b(change|update|modify|edit|replace|rename|remove|delete|add\s+a|make\s+(it|the|this)|switch\s+(it|the|this|to)|convert\s+(it|the|this)|sort\s+(by|the)|filter\s+(by|the))\b", RegexOptions.IgnoreCase)]
    private static partial Regex EditIntentRegex();
}
