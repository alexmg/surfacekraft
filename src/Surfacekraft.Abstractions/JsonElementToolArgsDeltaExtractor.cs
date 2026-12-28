using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Surfacekraft.Abstractions;

/// <summary>
/// Built-in, Native AOT–safe <see cref="IToolArgsDeltaExtractor"/> that inspects raw JSON SSE frames
/// (<see cref="JsonElement"/> or <see cref="JsonObject"/> in <see cref="ChatResponseUpdate.RawRepresentation"/>)
/// across common provider wire formats without requiring vendor SDK packages:
/// OpenAI Chat Completions, OpenAI Responses API, Anthropic Messages SSE (<c>content_block_start</c> /
/// <c>input_json_delta</c> / <c>content_block_stop</c>), Google Gemini (<c>functionCall</c>), and
/// AWS Bedrock Converse Stream (<c>contentBlockStart</c> / <c>contentBlockDelta</c> / <c>contentBlockStop</c>).
/// </summary>
public sealed class JsonElementToolArgsDeltaExtractor : IToolArgsDeltaExtractor
{
    private readonly Dictionary<int, CallState> _byIndex = [];
    private readonly Dictionary<string, CallState> _byItemId = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public bool CanExtract(ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);
        return update.RawRepresentation is JsonElement { ValueKind: JsonValueKind.Object } or JsonObject;
    }

    /// <inheritdoc />
    public IEnumerable<ToolArgsDeltaContent> Extract(ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        if (update.RawRepresentation is JsonElement { ValueKind: JsonValueKind.Object } element)
        {
            return ExtractFromObject(element);
        }

        if (update.RawRepresentation is JsonObject jsonObject)
        {
            using var doc = JsonDocument.Parse(jsonObject.ToJsonString());
            return ExtractFromObject(doc.RootElement.Clone()).ToList();
        }

        return [];
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractFromObject(JsonElement root)
    {
        // 1. OpenAI Chat Completions chunk: { "choices": [ { "delta": { "tool_calls": [ ... ] } } ] }
        if (root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array)
        {
            foreach (var delta in ExtractOpenAiChatCompletions(choices))
            {
                yield return delta;
            }

            yield break;
        }

        // 2. Typed event envelopes (OpenAI Responses API + Anthropic Messages SSE)
        if (root.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
        {
            var eventType = typeProp.GetString();
            switch (eventType)
            {
                case "response.output_item.added":
                    foreach (var d in ExtractOpenAiResponsesAdded(root)) yield return d;
                    yield break;

                case "response.function_call_arguments.delta":
                    foreach (var d in ExtractOpenAiResponsesDelta(root)) yield return d;
                    yield break;

                case "response.function_call_arguments.done":
                    foreach (var d in ExtractOpenAiResponsesDone(root)) yield return d;
                    yield break;

                case "content_block_start":
                    foreach (var d in ExtractAnthropicBlockStart(root)) yield return d;
                    yield break;

                case "content_block_delta":
                    foreach (var d in ExtractAnthropicBlockDelta(root)) yield return d;
                    yield break;

                case "content_block_stop":
                    foreach (var d in ExtractAnthropicBlockStop(root)) yield return d;
                    yield break;
            }
        }

        // 3. AWS Bedrock Converse Stream: contentBlockStart / contentBlockDelta / contentBlockStop
        if (root.TryGetProperty("contentBlockStart", out var bedrockStart) && bedrockStart.ValueKind == JsonValueKind.Object)
        {
            foreach (var d in ExtractBedrockBlockStart(bedrockStart)) yield return d;
            yield break;
        }

        if (root.TryGetProperty("contentBlockDelta", out var bedrockDelta) && bedrockDelta.ValueKind == JsonValueKind.Object)
        {
            foreach (var d in ExtractBedrockBlockDelta(bedrockDelta)) yield return d;
            yield break;
        }

        if (root.TryGetProperty("contentBlockStop", out var bedrockStop) && bedrockStop.ValueKind == JsonValueKind.Object)
        {
            foreach (var d in ExtractBedrockBlockStop(bedrockStop)) yield return d;
            yield break;
        }

        // 4. Google Gemini streaming chunk: { "candidates": [ { "content": { "parts": [ { "functionCall": { ... } } ] } } ] }
        if (root.TryGetProperty("candidates", out var candidates) && candidates.ValueKind == JsonValueKind.Array)
        {
            foreach (var d in ExtractGeminiFunctionCalls(candidates)) yield return d;
        }
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractOpenAiChatCompletions(JsonElement choices)
    {
        foreach (var choice in choices.EnumerateArray())
        {
            if (choice.ValueKind != JsonValueKind.Object ||
                !choice.TryGetProperty("delta", out var delta) ||
                delta.ValueKind != JsonValueKind.Object ||
                !delta.TryGetProperty("tool_calls", out var toolCalls) ||
                toolCalls.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var tc in toolCalls.EnumerateArray())
            {
                if (tc.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var index = TryGetInt(tc, "index") ?? 0;
                if (!_byIndex.TryGetValue(index, out var state))
                {
                    state = new CallState();
                    _byIndex[index] = state;
                }

                if (TryGetString(tc, "id") is { Length: > 0 } id)
                {
                    state.CallId = id;
                }

                string? argsDelta = null;
                if (tc.TryGetProperty("function", out var fn) && fn.ValueKind == JsonValueKind.Object)
                {
                    if (TryGetString(fn, "name") is { Length: > 0 } name)
                    {
                        state.ToolName = name;
                    }

                    if (TryGetString(fn, "arguments") is { Length: > 0 } args)
                    {
                        argsDelta = args;
                    }
                }

                if (string.IsNullOrEmpty(state.CallId))
                {
                    continue;
                }

                if (argsDelta is not null || !state.StartEmitted)
                {
                    state.StartEmitted = true;
                    yield return new ToolArgsDeltaContent(state.CallId, state.ToolName, argsDelta, isCompleted: false);
                }
            }
        }
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractOpenAiResponsesAdded(JsonElement root)
    {
        if (!root.TryGetProperty("item", out var item) || item.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        if (!string.Equals(TryGetString(item, "type"), "function_call", StringComparison.Ordinal))
        {
            yield break;
        }

        var callId = TryGetString(item, "call_id") ?? TryGetString(item, "id");
        var itemId = TryGetString(item, "id") ?? callId;
        var name = TryGetString(item, "name");
        if (string.IsNullOrEmpty(itemId) || string.IsNullOrEmpty(callId))
        {
            yield break;
        }

        var state = new CallState { CallId = callId, ToolName = name, StartEmitted = true };
        _byItemId[itemId] = state;
        _byItemId[callId] = state;
        yield return new ToolArgsDeltaContent(callId, name, argumentsDelta: null, isCompleted: false);
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractOpenAiResponsesDelta(JsonElement root)
    {
        var itemId = TryGetString(root, "item_id") ?? TryGetString(root, "call_id");
        if (string.IsNullOrEmpty(itemId) ||
            !_byItemId.TryGetValue(itemId, out var state) ||
            string.IsNullOrEmpty(state.CallId))
        {
            yield break;
        }

        var delta = TryGetString(root, "delta");
        if (!string.IsNullOrEmpty(delta))
        {
            yield return new ToolArgsDeltaContent(state.CallId, state.ToolName, delta, isCompleted: false);
        }
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractOpenAiResponsesDone(JsonElement root)
    {
        var itemId = TryGetString(root, "item_id") ?? TryGetString(root, "call_id");
        if (string.IsNullOrEmpty(itemId) ||
            !_byItemId.TryGetValue(itemId, out var state) ||
            string.IsNullOrEmpty(state.CallId))
        {
            yield break;
        }

        yield return new ToolArgsDeltaContent(state.CallId, state.ToolName, argumentsDelta: null, isCompleted: true);
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractAnthropicBlockStart(JsonElement root)
    {
        if (!root.TryGetProperty("content_block", out var block) || block.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        if (!string.Equals(TryGetString(block, "type"), "tool_use", StringComparison.Ordinal))
        {
            yield break;
        }

        var index = TryGetInt(root, "index") ?? 0;
        var callId = TryGetString(block, "id");
        var name = TryGetString(block, "name");
        if (string.IsNullOrEmpty(callId))
        {
            yield break;
        }

        _byIndex[index] = new CallState { CallId = callId, ToolName = name, StartEmitted = true };
        yield return new ToolArgsDeltaContent(callId, name, argumentsDelta: null, isCompleted: false);
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractAnthropicBlockDelta(JsonElement root)
    {
        var index = TryGetInt(root, "index") ?? -1;
        if (index < 0 ||
            !_byIndex.TryGetValue(index, out var state) ||
            string.IsNullOrEmpty(state.CallId) ||
            !root.TryGetProperty("delta", out var delta) ||
            delta.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        if (!string.Equals(TryGetString(delta, "type"), "input_json_delta", StringComparison.Ordinal))
        {
            yield break;
        }

        var partialJson = TryGetString(delta, "partial_json");
        if (!string.IsNullOrEmpty(partialJson))
        {
            yield return new ToolArgsDeltaContent(state.CallId, state.ToolName, partialJson, isCompleted: false);
        }
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractAnthropicBlockStop(JsonElement root)
    {
        var index = TryGetInt(root, "index") ?? -1;
        if (index < 0 ||
            !_byIndex.TryGetValue(index, out var state) ||
            string.IsNullOrEmpty(state.CallId))
        {
            yield break;
        }

        yield return new ToolArgsDeltaContent(state.CallId, state.ToolName, argumentsDelta: null, isCompleted: true);
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractBedrockBlockStart(JsonElement start)
    {
        var index = TryGetInt(start, "contentBlockIndex") ?? 0;
        if (!start.TryGetProperty("start", out var inner) ||
            inner.ValueKind != JsonValueKind.Object ||
            !inner.TryGetProperty("toolUse", out var toolUse) ||
            toolUse.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        var callId = TryGetString(toolUse, "toolUseId");
        var name = TryGetString(toolUse, "name");
        if (string.IsNullOrEmpty(callId))
        {
            yield break;
        }

        _byIndex[index] = new CallState { CallId = callId, ToolName = name, StartEmitted = true };
        yield return new ToolArgsDeltaContent(callId, name, argumentsDelta: null, isCompleted: false);
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractBedrockBlockDelta(JsonElement deltaEnvelope)
    {
        var index = TryGetInt(deltaEnvelope, "contentBlockIndex") ?? -1;
        if (index < 0 ||
            !_byIndex.TryGetValue(index, out var state) ||
            string.IsNullOrEmpty(state.CallId) ||
            !deltaEnvelope.TryGetProperty("delta", out var delta) ||
            delta.ValueKind != JsonValueKind.Object ||
            !delta.TryGetProperty("toolUse", out var toolUse) ||
            toolUse.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        var input = TryGetString(toolUse, "input");
        if (!string.IsNullOrEmpty(input))
        {
            yield return new ToolArgsDeltaContent(state.CallId, state.ToolName, input, isCompleted: false);
        }
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractBedrockBlockStop(JsonElement stop)
    {
        var index = TryGetInt(stop, "contentBlockIndex") ?? -1;
        if (index < 0 ||
            !_byIndex.TryGetValue(index, out var state) ||
            string.IsNullOrEmpty(state.CallId))
        {
            yield break;
        }

        yield return new ToolArgsDeltaContent(state.CallId, state.ToolName, argumentsDelta: null, isCompleted: true);
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractGeminiFunctionCalls(JsonElement candidates)
    {
        var callIndex = 0;
        foreach (var candidate in candidates.EnumerateArray())
        {
            if (candidate.ValueKind != JsonValueKind.Object ||
                !candidate.TryGetProperty("content", out var content) ||
                content.ValueKind != JsonValueKind.Object ||
                !content.TryGetProperty("parts", out var parts) ||
                parts.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var part in parts.EnumerateArray())
            {
                if (part.ValueKind != JsonValueKind.Object ||
                    !part.TryGetProperty("functionCall", out var fnCall) ||
                    fnCall.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var name = TryGetString(fnCall, "name");
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                var callId = TryGetString(fnCall, "id") ?? $"gemini-call-{callIndex++}";
                string? argsJson = null;
                if (fnCall.TryGetProperty("args", out var argsEl) && argsEl.ValueKind == JsonValueKind.Object)
                {
                    argsJson = argsEl.GetRawText();
                }

                yield return new ToolArgsDeltaContent(callId, name, argsJson, isCompleted: true);
            }
        }
    }

    private static string? TryGetString(JsonElement obj, string propertyName) =>
        obj.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;

    private static int? TryGetInt(JsonElement obj, string propertyName) =>
        obj.TryGetProperty(propertyName, out var prop) &&
        prop.ValueKind == JsonValueKind.Number &&
        prop.TryGetInt32(out var value)
            ? value
            : null;

    private sealed class CallState
    {
        public string? CallId { get; set; }
        public string? ToolName { get; set; }
        public bool StartEmitted { get; set; }
    }
}
