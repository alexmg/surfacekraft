using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.Diagnostics;
using A2UI.Extensions.AI;
using A2UI.Hosting.AGUI;
using A2UI.Hosting.CopilotKit;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace A2uiPlayground.Sample;

/// <summary>
/// Playground-specific <see cref="IA2uiAguiRunObserver"/> that emits <c>a2ui.pipeline</c>
/// AG-UI custom events powering the CopilotKit A2UI Playground build inspector and metrics UI.
/// </summary>
internal sealed partial class PlaygroundPipelineObserver : IA2uiAguiRunObserver
{
    public const string PipelineEventName = "a2ui.pipeline";

    private readonly string _modelName;
    private readonly CatalogService _catalogService;
    private readonly PlaygroundOptions _options;
    private readonly PlaygroundSpanTracker _spanTracker;
    private readonly Stopwatch _composeStopwatch = new();
    private readonly StringBuilder _attemptRawText = new();
    private readonly HashSet<string> _announcedJsonComponentIds = new(StringComparer.Ordinal);
    private readonly List<(string Id, string Macro)> _authoredMacros = [];
    private readonly HashSet<string> _recordedMacroIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Tool, Stopwatch Timer)> _activeToolCalls = new(StringComparer.Ordinal);
    private readonly List<(string Title, string Status, string? Time, string? Description)> _toolSteps = [];
    private PlaygroundSpanTracker.RunScope? _spanScope;
    private int _announcedExpressCount;
    private int _completedToolCount;
    private bool _preCompositionProgressEmitted;
    private bool _surfacePaintingStarted;

    public PlaygroundPipelineObserver(
        string modelName,
        CatalogService catalogService,
        PlaygroundOptions options,
        PlaygroundSpanTracker spanTracker)
    {
        _modelName = modelName;
        _catalogService = catalogService;
        _options = options;
        _spanTracker = spanTracker;
    }

    private static bool IsExpandedMacro(string name) =>
        PlaygroundMacros.ExpandedMacroNames.Contains(name) ||
        CodeLensMacros.ExpandedMacroNames.Contains(name);

    public IEnumerable<AgentResponseUpdate> OnToolCall(A2uiAguiRunContext context, FunctionCallContent call)
    {
        var toolName = string.IsNullOrWhiteSpace(call.Name) ? "tool" : call.Name;
        var callId = string.IsNullOrWhiteSpace(call.CallId) ? Guid.NewGuid().ToString("N")[..8] : call.CallId;
        _activeToolCalls[callId] = (toolName, Stopwatch.StartNew());

        var payload = new JsonObject
        {
            ["tool"] = toolName,
            ["callId"] = callId,
        };
        if (call.Arguments is { Count: > 0 })
        {
            try
            {
                payload["args"] = JsonSerializer.SerializeToNode(call.Arguments);
            }
            catch
            {
                // Ignore non-serializable tool args for telemetry.
            }
        }

        yield return Pipeline(context.RunStopwatch, "data:start", payload);

        if (!context.IsUpdate &&
            !_surfacePaintingStarted &&
            string.Equals(context.CatalogId, CatalogService.CodeLensCatalogId, StringComparison.Ordinal))
        {
            _toolSteps.Add((toolName, "current", $"{context.RunStopwatch.ElapsedMilliseconds}ms", null));
            foreach (var ev in EmitPreCompositionProgress(context, $"Running {toolName}"))
            {
                yield return ev;
            }
        }
    }

    public IEnumerable<AgentResponseUpdate> OnToolResult(A2uiAguiRunContext context, FunctionResultContent result)
    {
        var callId = result.CallId ?? string.Empty;
        string toolName = "tool";
        long durationMs = 0;

        if (!string.IsNullOrEmpty(callId) && _activeToolCalls.TryGetValue(callId, out var active))
        {
            _activeToolCalls.Remove(callId);
            toolName = active.Tool;
            active.Timer.Stop();
            durationMs = active.Timer.ElapsedMilliseconds;
        }
        else if (_activeToolCalls.Count > 0)
        {
            var first = _activeToolCalls.First();
            _activeToolCalls.Remove(first.Key);
            toolName = first.Value.Tool;
            first.Value.Timer.Stop();
            durationMs = first.Value.Timer.ElapsedMilliseconds;
        }

        var ok = result.Exception is null;
        _completedToolCount++;

        var payload = new JsonObject
        {
            ["tool"] = toolName,
            ["callId"] = callId,
            ["durationMs"] = durationMs,
            ["ok"] = ok,
        };
        if (!ok && result.Exception is not null)
        {
            payload["error"] = result.Exception.Message;
        }

        yield return Pipeline(context.RunStopwatch, "data:done", payload);

        if (_preCompositionProgressEmitted && !_surfacePaintingStarted)
        {
            for (var i = _toolSteps.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_toolSteps[i].Title, toolName, StringComparison.Ordinal) &&
                    string.Equals(_toolSteps[i].Status, "current", StringComparison.Ordinal))
                {
                    _toolSteps[i] = (toolName, "done", $"{durationMs}ms", ok ? null : result.Exception?.Message);
                    break;
                }
            }

            foreach (var ev in EmitPreCompositionProgress(context, $"Completed {toolName}"))
            {
                yield return ev;
            }
        }
    }

    private static readonly A2uiSurfaceEnvelopeOptions EnvelopeOptions = CopilotKitSurfaceEnvelope.CreateOptions();

    private IEnumerable<AgentResponseUpdate> EmitPreCompositionProgress(A2uiAguiRunContext context, string phase)
    {
        var total = Math.Max(1, _toolSteps.Count);
        var done = _toolSteps.Count(s => s.Status == "done");
        var percent = done == total && _activeToolCalls.Count == 0
            ? 88
            : Math.Min(82, 18 + (done * 56 / total));
        var elapsed = $"{context.RunStopwatch.Elapsed.TotalSeconds:0.0}s";
        var details = new (string Label, object Value, string? Hint)[]
        {
            ("Tools run", $"{_completedToolCount} done", _activeToolCalls.Count > 0 ? $"{_activeToolCalls.Count} active" : null),
            ("Catalog", "Roslyn CodeLens v1", null),
        };

        if (!_preCompositionProgressEmitted)
        {
            _preCompositionProgressEmitted = true;
            var (components, dataModel) = _catalogService.BuildOperationProgressSurface(
                surfaceId: context.SurfaceId,
                title: "Analyzing .NET workspace",
                subtitle: "Roslyn CodeLens MCP",
                status: "Analyzing",
                percent: percent,
                phase: phase,
                elapsed: elapsed,
                details: details,
                steps: _toolSteps);
            yield return A2uiSurfaceEmitter.CreateSurface(
                context.SurfaceId,
                context.CatalogId,
                components,
                dataModel,
                envelope: EnvelopeOptions);
        }
        else
        {
            var dataModel = CatalogService.BuildOperationProgressDataModel(
                status: "Analyzing",
                percent: percent,
                phase: phase,
                elapsed: elapsed,
                details: details,
                steps: _toolSteps);
            yield return A2uiSurfaceEmitter.UpdateDataModel(
                context.SurfaceId,
                dataModel,
                envelope: EnvelopeOptions);
        }
    }

    public IEnumerable<AgentResponseUpdate> OnRunStarting(A2uiAguiRunContext context)
    {
        _spanScope = _spanTracker.StartRun(context.SurfaceId, Activity.Current);
        var traceId = _spanScope.TraceId is { } tid && tid != default ? tid.ToString() : null;
        var traceUrl = _options.BuildAspireTraceUrl(traceId);

        var mode = ParsePlaygroundMode(context.RunInput?.ForwardedProperties);

        if (TryExtractUserAction(context.RunInput?.ForwardedProperties) is { } actionPayload)
        {
            yield return Pipeline(context.RunStopwatch, "user:action", actionPayload);
        }

        var runStartPayload = new JsonObject
        {
            ["mode"] = mode,
            ["model"] = _modelName,
            ["router"] = _modelName,
            ["composer"] = _modelName,
            ["format"] = context.RequestedFormat.ToWireName(),
            ["catalogId"] = context.CatalogId,
        };
        if (!string.IsNullOrEmpty(traceId))
        {
            runStartPayload["traceId"] = traceId;
        }

        if (!string.IsNullOrEmpty(traceUrl))
        {
            runStartPayload["traceUrl"] = traceUrl;
        }

        yield return Pipeline(context.RunStopwatch, "run:start", runStartPayload);

        yield return Pipeline(context.RunStopwatch, "route:decided", new JsonObject
        {
            ["tool"] = "generate_a2ui",
            ["kind"] = "dynamic",
        });

        _composeStopwatch.Restart();
    }

    public IEnumerable<AgentResponseUpdate> OnLifecycle(A2uiAguiRunContext context, A2uiLifecycleContent lifecycle)
    {
        var updates = new List<AgentResponseUpdate>();

        switch (lifecycle.Stage)
        {
            case A2uiLifecycleStage.AttemptStarted:
                _attemptRawText.Clear();
                _announcedExpressCount = 0;
                _announcedJsonComponentIds.Clear();
                _authoredMacros.Clear();
                _recordedMacroIds.Clear();

                updates.Add(Pipeline(context.RunStopwatch, "attempt:start", new JsonObject
                {
                    ["attempt"] = lifecycle.Attempt,
                    ["format"] = lifecycle.Format.ToWireName(),
                    ["isFallback"] = lifecycle.IsFallback,
                    ["model"] = _modelName,
                }));

                if (lifecycle.Attempt == 1 && !lifecycle.IsFallback)
                {
                    updates.Add(Pipeline(context.RunStopwatch, "compose:start", new JsonObject
                    {
                        ["model"] = _modelName,
                        ["format"] = lifecycle.Format.ToWireName(),
                    }));
                }

                break;

            case A2uiLifecycleStage.FirstToken:
                updates.Add(Pipeline(context.RunStopwatch, "compose:first-token"));
                break;

            case A2uiLifecycleStage.ValidationFailed:
                FlushTrailingExpressStatements(context.RunStopwatch, lifecycle.Format, updates);

                var errMsg = lifecycle.ErrorMessage ?? "The reply did not compile.";
                updates.Add(Pipeline(context.RunStopwatch, "validate", new JsonObject
                {
                    ["ok"] = false,
                    ["attempt"] = lifecycle.Attempt,
                    ["format"] = lifecycle.Format.ToWireName(),
                    ["isFallback"] = lifecycle.IsFallback,
                    ["rawError"] = errMsg,
                    ["errors"] = new JsonArray($"{lifecycle.Format.ToDisplayName()} did not compile: {errMsg}"),
                    ["components"] = 0,
                    ["retry"] = lifecycle.WillRetry,
                }));
                break;

            case A2uiLifecycleStage.FallbackToDirectJson:
                FlushTrailingExpressStatements(context.RunStopwatch, lifecycle.Format, updates);

                var fallbackErr = lifecycle.ErrorMessage ?? "Unknown compilation error";
                updates.Add(Pipeline(context.RunStopwatch, "validate", new JsonObject
                {
                    ["ok"] = false,
                    ["attempt"] = lifecycle.Attempt,
                    ["format"] = lifecycle.Format.ToWireName(),
                    ["isFallback"] = lifecycle.IsFallback,
                    ["rawError"] = fallbackErr,
                    ["fallbackTo"] = "json",
                    ["errors"] = new JsonArray(
                        $"Express did not compile again: {fallbackErr}",
                        "Writing the surface as JSON instead."),
                    ["components"] = 0,
                    ["retry"] = true,
                }));
                break;

            case A2uiLifecycleStage.Completed:
            case A2uiLifecycleStage.Failed:
                FlushTrailingExpressStatements(context.RunStopwatch, lifecycle.Format, updates);
                break;
        }

        return updates;
    }

    public IEnumerable<AgentResponseUpdate> OnRawTextDelta(A2uiAguiRunContext context, A2uiRawDeltaContent delta)
    {
        _attemptRawText.Append(delta.Delta);
        if (delta.Format != A2uiInferenceFormat.Express || !delta.Delta.Contains('\n'))
        {
            return [];
        }

        var currentText = _attemptRawText.ToString();
        if (!currentText.Contains("<a2ui>", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var stmts = SplitExpressStatements(currentText, withTail: false);
        return AnnounceExpressStatements(context.RunStopwatch, stmts);
    }

    public IEnumerable<AgentResponseUpdate> OnMessagesReceived(A2uiAguiRunContext context, A2uiMessagesContent content)
    {
        _surfacePaintingStarted = true;
        RecordAuthoredMacros(content.RawMessages);

        if (content.Format != A2uiInferenceFormat.DirectJson)
        {
            return [];
        }

        return AnnounceJsonComponents(context.RunStopwatch, content.RawMessages);
    }

    public IEnumerable<AgentResponseUpdate> OnSurfacePainted(
        A2uiAguiRunContext context,
        int componentCount,
        bool progressive,
        bool isUpdate)
    {
        _surfacePaintingStarted = true;
        var detail = new JsonObject
        {
            ["components"] = componentCount,
            ["progressive"] = progressive,
        };
        if (!progressive)
        {
            detail["updated"] = isUpdate;
        }

        return [Pipeline(context.RunStopwatch, "paint", detail)];
    }

    public IEnumerable<AgentResponseUpdate> OnRunFailed(
        A2uiAguiRunContext context,
        A2uiChatResult? result,
        string errorMessage) =>
    [
        Pipeline(context.RunStopwatch, "error", new JsonObject
        {
            ["message"] = errorMessage,
            ["detail"] = errorMessage,
            ["failed"] = true,
            ["attempts"] = result?.Attempts ?? 0,
            ["retries"] = result?.RetryCount ?? 0,
            ["usedFallback"] = result?.UsedFallback ?? false,
        }),
    ];

    public IEnumerable<AgentResponseUpdate> OnRunCompleted(
        A2uiAguiRunContext context,
        A2uiChatResult result,
        IReadOnlyList<JsonObject> finalComponents,
        JsonObject finalData)
    {
        var macroCount = 0;
        foreach (var (macroId, macroName) in _authoredMacros)
        {
            var prefix = $"{macroId}__";
            var expandedIds = finalComponents
                .Select(c => c["id"]?.GetValue<string>())
                .Where(id => !string.IsNullOrEmpty(id) &&
                    (string.Equals(id, macroId, StringComparison.Ordinal) ||
                     id!.StartsWith(prefix, StringComparison.Ordinal)))
                .Cast<string>()
                .ToList();

            if (expandedIds.Count == 0)
            {
                continue;
            }

            macroCount++;
            yield return Pipeline(context.RunStopwatch, "macro", new JsonObject
            {
                ["id"] = macroId,
                ["macro"] = macroName,
                ["components"] = expandedIds.Count,
                ["expandedIds"] = new JsonArray(expandedIds.Select(id => JsonValue.Create(id)).ToArray()),
            });
        }

        yield return Pipeline(context.RunStopwatch, "validate", new JsonObject
        {
            ["ok"] = true,
            ["errors"] = new JsonArray(),
            ["components"] = finalComponents.Count,
            ["attempts"] = result.Attempts,
            ["retries"] = result.RetryCount,
            ["usedFallback"] = result.UsedFallback,
            ["format"] = result.Format.ToWireName(),
        });

        var stats = BuildFormatStats(
            context.SurfaceId,
            context.CatalogId,
            result.Format,
            _modelName,
            result.RawReply,
            finalComponents,
            finalData,
            result.FirstTokenMs,
            _composeStopwatch.ElapsedMilliseconds,
            macroCount,
            result.Attempts,
            result.RetryCount,
            result.UsedFallback);

        yield return Pipeline(context.RunStopwatch, "format:stats", stats);
    }

    public IEnumerable<AgentResponseUpdate> OnRunFinished(A2uiAguiRunContext context, bool succeeded)
    {
        var summary = _spanTracker.CompleteRun(_spanScope);
        _spanScope = null;

        if (!string.IsNullOrEmpty(summary.TraceId) || summary.Stages.Count > 0)
        {
            var spanArray = new JsonArray();
            foreach (var stage in summary.Stages)
            {
                spanArray.Add(new JsonObject
                {
                    ["name"] = stage.Name,
                    ["count"] = stage.Count,
                    ["durationMs"] = stage.DurationMs,
                    ["maxMs"] = stage.MaxMs,
                    ["errors"] = stage.Errors,
                });
            }

            var spansPayload = new JsonObject
            {
                ["source"] = A2uiDiagnostics.ActivitySourceName,
                ["spans"] = spanArray,
            };

            if (!string.IsNullOrEmpty(summary.TraceId))
            {
                spansPayload["traceId"] = summary.TraceId;
                if (_options.BuildAspireTraceUrl(summary.TraceId) is { } traceUrl)
                {
                    spansPayload["traceUrl"] = traceUrl;
                }
            }

            yield return Pipeline(context.RunStopwatch, "spans", spansPayload);
        }

        yield return Pipeline(context.RunStopwatch, "done");
    }

    private static AgentResponseUpdate Pipeline(Stopwatch stopwatch, string stage, JsonObject? detail = null)
    {
        var payload = detail is not null ? (JsonObject)detail.DeepClone() : new JsonObject();
        payload["stage"] = stage;
        payload["t"] = stopwatch.ElapsedMilliseconds;
        return A2uiSurfaceEmitter.CustomEvent(PipelineEventName, payload);
    }

    private static string ParsePlaygroundMode(JsonElement? forwardedProps)
    {
        if (forwardedProps is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("mode", out var modeProp) &&
            modeProp.ValueKind == JsonValueKind.String)
        {
            var mode = modeProp.GetString();
            if (mode is "compose" or "dynamic" or "auto")
            {
                return mode;
            }
        }

        return "compose";
    }

    private static JsonObject? TryExtractUserAction(JsonElement? forwardedProps)
    {
        if (forwardedProps is not { ValueKind: JsonValueKind.Object } root ||
            !root.TryGetProperty("copilotkit", out var ck) ||
            ck.ValueKind != JsonValueKind.Object ||
            !ck.TryGetProperty("ui", out var ui) ||
            ui.ValueKind != JsonValueKind.Object ||
            !ui.TryGetProperty("action", out var actionEl) ||
            actionEl.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var parsed = JsonNode.Parse(actionEl.GetRawText()) as JsonObject;
        if (parsed is null)
        {
            return null;
        }

        var actionName = parsed["name"]?.GetValue<string>()
            ?? parsed["action"]?["name"]?.GetValue<string>()
            ?? "action";
        var surfaceId = parsed["surfaceId"]?.GetValue<string>()
            ?? (ui.TryGetProperty("surfaceId", out var directSid) && directSid.ValueKind == JsonValueKind.String
                ? directSid.GetString()
                : null);
        var sourceComponentId = parsed["sourceComponentId"]?.GetValue<string>();
        var contextNode = parsed["context"]?.DeepClone();

        var payload = new JsonObject
        {
            ["name"] = actionName,
            ["payload"] = parsed,
        };
        if (!string.IsNullOrEmpty(surfaceId))
        {
            payload["surfaceId"] = surfaceId;
        }

        if (!string.IsNullOrEmpty(sourceComponentId))
        {
            payload["sourceComponentId"] = sourceComponentId;
        }

        if (contextNode is not null)
        {
            payload["context"] = contextNode;
        }

        return payload;
    }

    private void RecordAuthoredMacros(IReadOnlyList<JsonObject> rawMessages)
    {
        foreach (var msg in rawMessages)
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
                if (string.IsNullOrEmpty(id) ||
                    string.IsNullOrEmpty(type) ||
                    !IsExpandedMacro(type) ||
                    !_recordedMacroIds.Add(id))
                {
                    continue;
                }

                _authoredMacros.Add((id, type));
            }
        }
    }

    private void FlushTrailingExpressStatements(
        Stopwatch runStopwatch,
        A2uiInferenceFormat format,
        List<AgentResponseUpdate> updates)
    {
        if (format != A2uiInferenceFormat.Express || _attemptRawText.Length == 0)
        {
            return;
        }

        var fullText = _attemptRawText.ToString();
        if (!fullText.Contains("<a2ui>", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var hasClose = fullText.Contains("</a2ui>", StringComparison.OrdinalIgnoreCase);
        var stmts = SplitExpressStatements(fullText, withTail: hasClose);
        updates.AddRange(AnnounceExpressStatements(runStopwatch, stmts));
    }

    private List<AgentResponseUpdate> AnnounceExpressStatements(
        Stopwatch runStopwatch,
        IReadOnlyList<string> statements)
    {
        var updates = new List<AgentResponseUpdate>();
        for (var i = _announcedExpressCount; i < statements.Count; i++)
        {
            var line = statements[i];
            var match = ExpressAssignmentRegex().Match(line);
            if (match.Success)
            {
                var compType = match.Groups[2].Value;
                var detail = new JsonObject
                {
                    ["id"] = match.Groups[1].Value,
                    ["component"] = compType,
                    ["n"] = statements.Count,
                    ["chars"] = line.Length,
                    ["line"] = line,
                    ["format"] = "express",
                };
                if (IsExpandedMacro(compType))
                {
                    detail["isMacro"] = true;
                }

                updates.Add(Pipeline(runStopwatch, "compose:component", detail));
            }
            else
            {
                updates.Add(Pipeline(runStopwatch, "compose:line", new JsonObject
                {
                    ["line"] = line,
                    ["format"] = "express",
                }));
            }
        }

        _announcedExpressCount = statements.Count;
        return updates;
    }

    private IEnumerable<AgentResponseUpdate> AnnounceJsonComponents(
        Stopwatch runStopwatch,
        IReadOnlyList<JsonObject> messages)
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
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(type) || !_announcedJsonComponentIds.Add(id))
                {
                    continue;
                }

                var serialized = comp.ToJsonString();
                var detail = new JsonObject
                {
                    ["id"] = id,
                    ["component"] = type,
                    ["n"] = _announcedJsonComponentIds.Count,
                    ["chars"] = serialized.Length,
                    ["line"] = serialized,
                    ["format"] = "json",
                };
                if (IsExpandedMacro(type))
                {
                    detail["isMacro"] = true;
                }

                yield return Pipeline(runStopwatch, "compose:component", detail);
            }
        }
    }

    private JsonObject BuildFormatStats(
        string surfaceId,
        string catalogId,
        A2uiInferenceFormat format,
        string modelName,
        string rawReply,
        IReadOnlyList<JsonObject> components,
        JsonObject dataModel,
        long? firstTokenMs,
        long composeMs,
        int macroCount,
        int attempts,
        int retries,
        bool usedFallback)
    {
        var createPayload = new JsonObject
        {
            ["surfaceId"] = surfaceId,
            ["catalogId"] = catalogId,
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
            using (_spanTracker.EnterAmbientFallback(_spanScope))
            {
                expressChars = _catalogService.ResolveDecompiler(catalogId, finalOps).Decompile(finalOps).Express.Length;
            }
        }
        catch
        {
            expressChars = rawReply.Length;
        }

        var stats = new JsonObject
        {
            ["format"] = format.ToWireName(),
            ["model"] = modelName,
            ["outputChars"] = rawReply.Length,
            ["jsonChars"] = jsonChars,
            ["expressChars"] = expressChars,
            ["wireChars"] = jsonChars,
            ["firstTokenMs"] = firstTokenMs,
            ["composeMs"] = composeMs,
            ["macros"] = macroCount,
            ["attempts"] = attempts,
            ["retries"] = retries,
            ["usedFallback"] = usedFallback,
        };

        if (format == A2uiInferenceFormat.Express && !string.IsNullOrWhiteSpace(rawReply))
        {
            stats["express"] = rawReply.Trim();
        }

        return stats;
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

    [GeneratedRegex(@"^\s*([A-Za-z_]\w*)\s*=\s*([A-Z]\w*)\(")]
    private static partial Regex ExpressAssignmentRegex();
}
