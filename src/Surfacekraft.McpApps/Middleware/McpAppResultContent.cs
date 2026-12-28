using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Surfacekraft.McpApps;

/// <summary>
/// Transport-neutral <see cref="AIContent"/> emitted when a UI-linked MCP App tool execution completes
/// (driving SEP-1865 <c>ui/notifications/tool-result</c>).
/// </summary>
public sealed class McpAppResultContent(
    string appId,
    JsonNode toolResult,
    bool isError = false,
    string? errorMessage = null,
    bool isCancelled = false) : AIContent
{
    /// <summary>Gets the MCP App invocation identifier.</summary>
    public string AppId { get; } = !string.IsNullOrWhiteSpace(appId)
        ? appId
        : throw new ArgumentException("AppId is required.", nameof(appId));

    /// <summary>Gets the serialized MCP tool execution result payload.</summary>
    public JsonNode ToolResult { get; } = toolResult ?? throw new ArgumentNullException(nameof(toolResult));

    /// <summary>Gets a value indicating whether the tool call returned or threw an error.</summary>
    public bool IsError { get; } = isError;

    /// <summary>Gets an optional error message when <see cref="IsError"/> is <see langword="true"/>.</summary>
    public string? ErrorMessage { get; } = errorMessage;

    /// <summary>Gets a value indicating whether the tool invocation was cancelled by the host or user.</summary>
    public bool IsCancelled { get; } = isCancelled;
}
