using Microsoft.Extensions.AI;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Represents an incremental tool-call argument delta streamed from an underlying model provider
/// prior to materialized <see cref="FunctionCallContent"/> completion.
/// </summary>
public sealed class IntelligentUiToolArgsDeltaContent : AIContent
{
    /// <summary>Initializes a new <see cref="IntelligentUiToolArgsDeltaContent"/>.</summary>
    public IntelligentUiToolArgsDeltaContent(
        string callId,
        string? toolName = null,
        string? argumentsDelta = null,
        bool isCompleted = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(callId);

        CallId = callId;
        ToolName = toolName;
        ArgumentsDelta = argumentsDelta;
        IsCompleted = isCompleted;
    }

    /// <summary>Gets the provider-assigned tool call identifier.</summary>
    public string CallId { get; }

    /// <summary>Gets the tool name when known (typically present on the first delta for a call).</summary>
    public string? ToolName { get; }

    /// <summary>Gets the incremental JSON argument fragment, if any.</summary>
    public string? ArgumentsDelta { get; }

    /// <summary>Gets a value indicating whether the provider signaled argument streaming completion for this call.</summary>
    public bool IsCompleted { get; }
}
