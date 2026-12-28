using Microsoft.Extensions.AI;

namespace Surfacekraft.Abstractions;

/// <summary>
/// <see cref="AIContent"/> carrying an incremental raw tool-call JSON argument delta emitted while
/// a model streams a tool call (used by Open Intelligent UI progressive rendering and MCP Apps
/// <c>ui/notifications/tool-input-partial</c> streaming).
/// </summary>
public sealed class ToolArgsDeltaContent : AIContent
{
    /// <summary>Initializes a new <see cref="ToolArgsDeltaContent"/>.</summary>
    public ToolArgsDeltaContent(
        string callId,
        string? toolName,
        string? argumentsDelta,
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

    /// <summary>Gets the tool name when known on this delta chunk.</summary>
    public string? ToolName { get; }

    /// <summary>Gets the incremental raw JSON arguments fragment, if any.</summary>
    public string? ArgumentsDelta { get; }

    /// <summary>Gets a value indicating whether the argument stream for <see cref="CallId"/> has completed.</summary>
    public bool IsCompleted { get; }
}
