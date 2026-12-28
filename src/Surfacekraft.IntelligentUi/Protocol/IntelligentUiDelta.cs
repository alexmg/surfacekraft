using System.Text.Json.Nodes;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Transport-neutral incremental mutation emitted by <see cref="IntelligentUiArgsParser"/> and
/// <see cref="IntelligentUiChatClient"/> as a <c>generateSandboxedUi</c> widget streams.
/// </summary>
/// <param name="ToolCallId">Originating <c>generateSandboxedUi</c> tool call ID.</param>
/// <param name="MessageId">Canonical activity/widget message ID (<c>{toolCallId}-activity</c>).</param>
/// <param name="Kind">Mutation kind.</param>
/// <param name="PropertyName">Target top-level property name for <see cref="IntelligentUiDeltaKind.AddProperty"/> or <see cref="IntelligentUiDeltaKind.AppendArrayItem"/>.</param>
/// <param name="Value">JSON value for <see cref="IntelligentUiDeltaKind.AddProperty"/>.</param>
/// <param name="ArrayItem">String value appended for <see cref="IntelligentUiDeltaKind.AppendArrayItem"/>.</param>
/// <param name="InitialHeight">Optional initial height for <see cref="IntelligentUiDeltaKind.Snapshot"/>.</param>
/// <param name="Generating">Generation flag for <see cref="IntelligentUiDeltaKind.Snapshot"/>.</param>
public sealed record IntelligentUiDelta(
    string ToolCallId,
    string MessageId,
    IntelligentUiDeltaKind Kind,
    string? PropertyName = null,
    JsonNode? Value = null,
    string? ArrayItem = null,
    double? InitialHeight = null,
    bool Generating = true);
