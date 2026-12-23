using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Extracts latest user text, conversation summaries, and prior A2UI surfaces from AG-UI
/// <see cref="RunAgentInput"/> histories (including stashed <c>activity</c> messages preserved by
/// <see cref="AguiActivityMessageMiddleware"/>).
/// </summary>
public static partial class AguiConversationInspector
{
    /// <summary>Default maximum number of trailing messages inspected when summarizing conversation history.</summary>
    public const int DefaultMaxHistoryMessages = 16;

    /// <summary>Default maximum character length retained for extracted user prompt text.</summary>
    public const int DefaultMaxPromptChars = 8_000;

    /// <summary>AG-UI activity type emitted by Intelligent UI widgets (<c>open-generative-ui</c>).</summary>
    public const string IntelligentUiActivityType = "open-generative-ui";

    /// <summary>AG-UI activity type emitted by MCP Apps surfaces (<c>mcp-app</c>).</summary>
    public const string McpAppActivityType = "mcp-app";

    /// <summary>
    /// Extracts non-empty AG-UI <see cref="AGUIContext"/> entries from <paramref name="runInput"/>
    /// (for example, CopilotKit <c>designSkill</c> or <c>sandboxFunctions</c> context descriptors).
    /// </summary>
    public static IReadOnlyList<AGUIContext> ExtractContextEntries(RunAgentInput? runInput)
    {
        if (runInput?.Context is not { Count: > 0 } context)
        {
            return [];
        }

        var entries = new List<AGUIContext>(context.Count);
        foreach (var item in context)
        {
            if (item is not null &&
                (!string.IsNullOrWhiteSpace(item.Description) || !string.IsNullOrWhiteSpace(item.Value)))
            {
                entries.Add(item);
            }
        }

        return entries;
    }

    /// <summary>Extracts and truncates the most recent non-empty user message text from <paramref name="runInput"/> or <paramref name="fallbackMessages"/>.</summary>
    public static string ExtractLatestUserText(
        RunAgentInput? runInput,
        IReadOnlyList<ChatMessage> fallbackMessages,
        int maxPromptChars = DefaultMaxPromptChars)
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
                        return Truncate(text, maxPromptChars);
                    }
                }
            }
        }

        for (var i = fallbackMessages.Count - 1; i >= 0; i--)
        {
            if (fallbackMessages[i].Role == ChatRole.User && !string.IsNullOrWhiteSpace(fallbackMessages[i].Text))
            {
                return Truncate(fallbackMessages[i].Text, maxPromptChars);
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// Resolves a prior surface from AG-UI history that should be updated in place:
    /// checks <paramref name="explicitTargetSurfaceId"/>, then optional <paramref name="customSurfaceIdResolver"/>,
    /// then an explicit surface ID mention in <paramref name="latestUserPrompt"/>, and finally
    /// (when <paramref name="enableEditIntentHeuristic"/> is <c>true</c>) an edit-intent heuristic on the most recent surface.
    /// </summary>
    public static AguiPriorSurface? FindTargetPriorSurface(
        RunAgentInput? runInput,
        string activityType,
        string? explicitTargetSurfaceId,
        string latestUserPrompt,
        Func<RunAgentInput, IReadOnlyDictionary<string, AguiPriorSurface>, string?>? customSurfaceIdResolver = null,
        bool enableEditIntentHeuristic = true,
        string operationsPropertyName = A2uiSurfaceEnvelopeOptions.DefaultOperationsPropertyName)
    {
        if (runInput is null)
        {
            return null;
        }

        var surfaces = ExtractSurfacesFromHistory(runInput, activityType, operationsPropertyName);
        if (surfaces.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(explicitTargetSurfaceId) &&
            surfaces.TryGetValue(explicitTargetSurfaceId, out var explicitTarget))
        {
            return explicitTarget;
        }

        if (customSurfaceIdResolver is not null)
        {
            var customId = customSurfaceIdResolver(runInput, surfaces);
            if (!string.IsNullOrWhiteSpace(customId) &&
                surfaces.TryGetValue(customId, out var customTarget))
            {
                return customTarget;
            }
        }

        foreach (var (sid, surface) in surfaces)
        {
            if (!string.IsNullOrEmpty(latestUserPrompt) &&
                latestUserPrompt.Contains(sid, StringComparison.Ordinal))
            {
                return surface;
            }
        }

        if (enableEditIntentHeuristic && LooksLikeSurfaceEditRequest(latestUserPrompt))
        {
            return surfaces.Values.Last();
        }

        return null;
    }

    /// <summary>
    /// Scans AG-UI messages, tool results, and stashed activity messages in <paramref name="runInput"/>
    /// to reconstruct prior surfaces keyed by surface ID.
    /// </summary>
    public static Dictionary<string, AguiPriorSurface> ExtractSurfacesFromHistory(
        RunAgentInput runInput,
        string activityType = A2uiSurfaceEnvelopeOptions.DefaultActivityType,
        string operationsPropertyName = A2uiSurfaceEnvelopeOptions.DefaultOperationsPropertyName)
    {
        ArgumentNullException.ThrowIfNull(runInput);
        ArgumentException.ThrowIfNullOrWhiteSpace(activityType);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationsPropertyName);

        var result = new Dictionary<string, AguiPriorSurface>(StringComparer.Ordinal);

        if (runInput.Messages is { Count: > 0 } messages)
        {
            foreach (var msg in messages)
            {
                if (msg is AGUIActivityMessage activity &&
                    string.Equals(activity.ActivityType, activityType, StringComparison.Ordinal))
                {
                    var parsed = ParseActivitySurface(activity.Content, operationsPropertyName);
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
                string.Equals(actType.GetString(), activityType, StringComparison.Ordinal) &&
                activityEl.TryGetProperty("content", out var contentEl))
            {
                var parsed = ParseActivitySurface(contentEl, operationsPropertyName);
                if (parsed is not null)
                {
                    result[parsed.SurfaceId] = parsed;
                }
            }
        }

        return result;
    }

    /// <summary>Formats a compact multi-turn conversation summary from AG-UI or fallback chat history.</summary>
    public static string BuildConversationSummary(
        RunAgentInput? runInput,
        IReadOnlyList<ChatMessage> fallback,
        string activityType = A2uiSurfaceEnvelopeOptions.DefaultActivityType,
        int maxHistoryMessages = DefaultMaxHistoryMessages,
        int maxPromptChars = DefaultMaxPromptChars)
    {
        var lines = new List<string>();
        if (runInput?.Messages is { Count: > 0 } aguiMessages)
        {
            var slice = aguiMessages.Skip(Math.Max(0, aguiMessages.Count - maxHistoryMessages));
            foreach (var msg in slice)
            {
                switch (msg)
                {
                    case AGUIUserMessage u:
                        var uText = Truncate(ExtractContentText(u.Content), maxPromptChars);
                        if (!string.IsNullOrWhiteSpace(uText)) lines.Add($"user: {uText}");
                        break;
                    case AGUIAssistantMessage a when !string.IsNullOrWhiteSpace(a.Content):
                        lines.Add($"assistant: {Truncate(a.Content, 1200)}");
                        break;
                    case AGUIActivityMessage act when string.Equals(act.ActivityType, activityType, StringComparison.Ordinal):
                        if (act.Content.ValueKind == JsonValueKind.Object &&
                            act.Content.TryGetProperty("surfaceId", out var sid))
                        {
                            lines.Add($"assistant: [Rendered surface \"{sid.GetString()}\"]");
                        }
                        break;
                    case AGUIActivityMessage act when string.Equals(act.ActivityType, IntelligentUiActivityType, StringComparison.Ordinal):
                        lines.Add("assistant: [Rendered interactive widget]");
                        break;
                    case AGUIActivityMessage act when string.Equals(act.ActivityType, McpAppActivityType, StringComparison.Ordinal):
                        lines.Add(FormatMcpAppSummary(act.Content));
                        break;
                }
            }

            foreach (var (_, activityEl) in EnumerateStashedActivityMessages(runInput.ForwardedProperties))
            {
                if (activityEl.TryGetProperty("activityType", out var actType) &&
                    actType.ValueKind == JsonValueKind.String)
                {
                    var typeName = actType.GetString();
                    if (string.Equals(typeName, IntelligentUiActivityType, StringComparison.Ordinal))
                    {
                        lines.Add("assistant: [Rendered interactive widget]");
                    }
                    else if (string.Equals(typeName, McpAppActivityType, StringComparison.Ordinal))
                    {
                        var contentEl = activityEl.TryGetProperty("content", out var c) ? c : default;
                        lines.Add(FormatMcpAppSummary(contentEl));
                    }
                }
            }
        }
        else
        {
            foreach (var m in fallback.TakeLast(8))
            {
                if (!string.IsNullOrWhiteSpace(m.Text))
                {
                    lines.Add($"{m.Role.Value}: {Truncate(m.Text, maxPromptChars)}");
                }
            }
        }

        return string.Join("\n", lines.TakeLast(8));
    }

    /// <summary>Enumerates <c>activity</c> messages stashed under <c>forwardedProps._activityMessages</c> by <see cref="AguiActivityMessageMiddleware"/>.</summary>
    public static IEnumerable<(int MessageIndex, JsonElement Activity)> EnumerateStashedActivityMessages(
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

    /// <summary>Reads the original message count recorded by <see cref="AguiActivityMessageMiddleware"/>, or returns <c>0</c>.</summary>
    public static int GetOriginalMessageCount(JsonElement? forwardedProps)
    {
        if (forwardedProps is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty(AguiActivityMessageMiddleware.OriginalMessageCountKey, out var countEl) &&
            countEl.TryGetInt32(out var count))
        {
            return count;
        }

        return 0;
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="prompt"/> matches common follow-up UI edit phrasing.</summary>
    public static bool LooksLikeSurfaceEditRequest(string prompt) =>
        !string.IsNullOrWhiteSpace(prompt) && EditIntentRegex().IsMatch(prompt);

    /// <summary>Parses a surface activity <paramref name="content"/> JSON element into an <see cref="AguiPriorSurface"/>, if valid.</summary>
    public static AguiPriorSurface? ParseActivitySurface(
        JsonElement content,
        string operationsPropertyName = A2uiSurfaceEnvelopeOptions.DefaultOperationsPropertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationsPropertyName);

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

        if (!content.TryGetProperty(operationsPropertyName, out var opsProp) || opsProp.ValueKind != JsonValueKind.Array)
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

        var (components, dataModel) = A2uiSurfaceStateExtractor.ExtractSurfaceState(ops);
        return components.Count > 0 ? new AguiPriorSurface(surfaceId, components, dataModel) : null;
    }

    /// <summary>Parses a tool-call JSON result string containing a <c>surface</c> payload into an <see cref="AguiPriorSurface"/>.</summary>
    public static AguiPriorSurface? ParseToolSurfaceResult(string content)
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
            return new AguiPriorSurface(surfaceId, components, data);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Extracts plain text from an <see cref="AGUIContent"/> payload.</summary>
    public static string ExtractContentText(AGUIContent content)
    {
        if (content.Value is null)
        {
            return string.Empty;
        }

        return content.IsText
            ? content.Value.ToString() ?? string.Empty
            : content.ToString() ?? string.Empty;
    }

    private static string FormatMcpAppSummary(JsonElement content)
    {
        if (content.ValueKind == JsonValueKind.Object &&
            content.TryGetProperty("toolName", out var toolProp) &&
            toolProp.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(toolProp.GetString()))
        {
            return $"assistant: [Rendered MCP App \"{toolProp.GetString()}\"]";
        }

        return "assistant: [Rendered MCP App]";
    }

    private static string Truncate(string text, int maxLen) =>
        text.Length <= maxLen ? text : text[..maxLen];

    [GeneratedRegex(@"\b(change|update|modify|edit|replace|rename|remove|delete|add\s+a|make\s+(it|the|this)|switch\s+(it|the|this|to)|convert\s+(it|the|this)|sort\s+(by|the)|filter\s+(by|the))\b", RegexOptions.IgnoreCase)]
    private static partial Regex EditIntentRegex();
}
