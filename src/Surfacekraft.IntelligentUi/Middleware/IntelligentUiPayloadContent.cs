using Microsoft.Extensions.AI;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// <see cref="AIContent"/> emitted by <see cref="IntelligentUiChatClient"/> carrying the finalized
/// <see cref="IntelligentUiPayload"/> for a completed <c>generateSandboxedUi</c> invocation.
/// </summary>
public sealed class IntelligentUiPayloadContent(
    string toolCallId,
    IntelligentUiPayload payload,
    bool wasStreamed,
    string? rawArgumentsJson = null) : AIContent
{
    /// <summary>Gets the originating tool call ID.</summary>
    public string ToolCallId { get; } = !string.IsNullOrWhiteSpace(toolCallId)
        ? toolCallId
        : throw new ArgumentException("Tool call ID is required.", nameof(toolCallId));

    /// <summary>Gets the canonical widget message ID (<c>{toolCallId}-activity</c>).</summary>
    public string MessageId { get; } = IntelligentUiConstants.FormatActivityMessageId(toolCallId);

    /// <summary>Gets the assembled <see cref="IntelligentUiPayload"/>.</summary>
    public IntelligentUiPayload Payload { get; } = payload ?? throw new ArgumentNullException(nameof(payload));

    /// <summary>Gets a value indicating whether incremental <see cref="IntelligentUiDeltaContent"/> updates were already streamed for this call.</summary>
    public bool WasStreamed { get; } = wasStreamed;

    /// <summary>Gets optional serialized raw tool-call JSON arguments for buffered calls.</summary>
    public string? RawArgumentsJson { get; } = rawArgumentsJson;
}
