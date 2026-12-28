using System.Text;
using Microsoft.Extensions.AI;
using OpenAI.Chat;
using OpenAI.Responses;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Extracts live incremental tool-call argument deltas from <see cref="ChatResponseUpdate.RawRepresentation"/>
/// produced by <c>Microsoft.Extensions.AI.OpenAI</c> for both Chat Completions
/// (<see cref="StreamingChatCompletionUpdate"/>) and the Responses API
/// (<see cref="StreamingResponseOutputItemAddedUpdate"/> / <see cref="StreamingResponseFunctionCallArgumentsDeltaUpdate"/>).
/// </summary>
public sealed class OpenAiToolArgsDeltaExtractor : IToolArgsDeltaExtractor
{
    private readonly Dictionary<int, CallMetadata> _chatCompletionsByIndex = [];
    private readonly Dictionary<string, CallMetadata> _responsesByItemId = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public bool CanExtract(ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);
#pragma warning disable OPENAI001
        return update.RawRepresentation is StreamingChatCompletionUpdate or StreamingResponseUpdate;
#pragma warning restore OPENAI001
    }

    /// <inheritdoc />
    public IEnumerable<ToolArgsDeltaContent> Extract(ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        if (update.RawRepresentation is StreamingChatCompletionUpdate chatUpdate)
        {
            return ExtractChatCompletionDeltas(chatUpdate);
        }

#pragma warning disable OPENAI001
        if (update.RawRepresentation is StreamingResponseUpdate responseUpdate)
        {
            return ExtractResponsesApiDeltas(responseUpdate);
        }
#pragma warning restore OPENAI001

        return [];
    }

    private IEnumerable<ToolArgsDeltaContent> ExtractChatCompletionDeltas(
        StreamingChatCompletionUpdate chatUpdate)
    {
        if (chatUpdate.ToolCallUpdates is not { Count: > 0 } toolCallUpdates)
        {
            yield break;
        }

        foreach (var toolCall in toolCallUpdates)
        {
            if (!_chatCompletionsByIndex.TryGetValue(toolCall.Index, out var meta))
            {
                meta = new CallMetadata();
                _chatCompletionsByIndex[toolCall.Index] = meta;
            }

            if (!string.IsNullOrEmpty(toolCall.ToolCallId))
            {
                meta.CallId = toolCall.ToolCallId;
            }

            if (!string.IsNullOrEmpty(toolCall.FunctionName))
            {
                meta.ToolName = toolCall.FunctionName;
            }

            if (string.IsNullOrEmpty(meta.CallId))
            {
                continue;
            }

            string? delta = null;
            if (toolCall.FunctionArgumentsUpdate is { } argData && !argData.ToMemory().IsEmpty)
            {
                delta = Encoding.UTF8.GetString(argData.ToMemory().Span);
            }

            if (delta is not null || !meta.StartEmitted)
            {
                meta.StartEmitted = true;
                yield return new ToolArgsDeltaContent(
                    meta.CallId,
                    meta.ToolName,
                    delta,
                    isCompleted: false);
            }
        }
    }

#pragma warning disable OPENAI001
    private IEnumerable<ToolArgsDeltaContent> ExtractResponsesApiDeltas(
        StreamingResponseUpdate responseUpdate)
    {
        switch (responseUpdate)
        {
            case StreamingResponseOutputItemAddedUpdate { Item: FunctionCallResponseItem fcri }:
            {
                var callId = !string.IsNullOrEmpty(fcri.CallId) ? fcri.CallId : fcri.Id;
                if (string.IsNullOrEmpty(fcri.Id) || string.IsNullOrEmpty(callId))
                {
                    yield break;
                }

                var meta = new CallMetadata
                {
                    CallId = callId,
                    ToolName = fcri.FunctionName,
                    StartEmitted = true,
                };
                _responsesByItemId[fcri.Id] = meta;

                yield return new ToolArgsDeltaContent(
                    callId,
                    fcri.FunctionName,
                    argumentsDelta: null,
                    isCompleted: false);
                yield break;
            }

            case StreamingResponseFunctionCallArgumentsDeltaUpdate deltaUpdate:
            {
                if (string.IsNullOrEmpty(deltaUpdate.ItemId) ||
                    !_responsesByItemId.TryGetValue(deltaUpdate.ItemId, out var meta) ||
                    string.IsNullOrEmpty(meta.CallId))
                {
                    yield break;
                }

                var deltaText = DecodeBinaryOrString(deltaUpdate.Delta);
                if (!string.IsNullOrEmpty(deltaText))
                {
                    yield return new ToolArgsDeltaContent(
                        meta.CallId,
                        meta.ToolName,
                        deltaText,
                        isCompleted: false);
                }

                yield break;
            }

            case StreamingResponseFunctionCallArgumentsDoneUpdate doneUpdate:
            {
                if (string.IsNullOrEmpty(doneUpdate.ItemId) ||
                    !_responsesByItemId.TryGetValue(doneUpdate.ItemId, out var meta) ||
                    string.IsNullOrEmpty(meta.CallId))
                {
                    yield break;
                }

                yield return new ToolArgsDeltaContent(
                    meta.CallId,
                    meta.ToolName,
                    argumentsDelta: null,
                    isCompleted: true);
                yield break;
            }
        }
    }
#pragma warning restore OPENAI001

    private static string? DecodeBinaryOrString(BinaryData? data) =>
        data is not null && !data.ToMemory().IsEmpty
            ? Encoding.UTF8.GetString(data.ToMemory().Span)
            : null;

    private sealed class CallMetadata
    {
        public string? CallId { get; set; }
        public string? ToolName { get; set; }
        public bool StartEmitted { get; set; }
    }
}
