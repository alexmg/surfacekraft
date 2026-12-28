using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Surfacekraft.McpApps;

/// <summary>
/// <see cref="AIContent"/> emitted by <see cref="McpAppsChatClient"/> while an LLM is streaming
/// partial tool-call arguments for a UI-linked MCP App tool (driving SEP-1865
/// <c>ui/notifications/tool-input-partial</c>).
/// </summary>
public sealed class McpAppToolInputPartialContent(
    string appId,
    string callId,
    string serverId,
    string serverName,
    string toolName,
    string partialArgumentsJson,
    McpAppInvocationRecord? record = null,
    JsonObject? partialArguments = null,
    bool isFinal = false) : AIContent
{
    /// <summary>Gets the pre-allocated MCP App invocation identifier.</summary>
    public string AppId { get; } = !string.IsNullOrWhiteSpace(appId)
        ? appId
        : throw new ArgumentException("AppId is required.", nameof(appId));

    /// <summary>Gets the provider tool call identifier.</summary>
    public string CallId { get; } = !string.IsNullOrWhiteSpace(callId)
        ? callId
        : throw new ArgumentException("CallId is required.", nameof(callId));

    /// <summary>Gets the owning MCP server identifier.</summary>
    public string ServerId { get; } = serverId;

    /// <summary>Gets the owning MCP server display name.</summary>
    public string ServerName { get; } = serverName;

    /// <summary>Gets the MCP tool name.</summary>
    public string ToolName { get; } = toolName;

    /// <summary>Gets the accumulated raw JSON arguments text streamed so far.</summary>
    public string PartialArgumentsJson { get; } = partialArgumentsJson ?? string.Empty;

    /// <summary>Gets the pre-registered <see cref="McpAppInvocationRecord"/> once the <c>ui://</c> resource pre-fetch completes.</summary>
    public McpAppInvocationRecord? Record { get; } = record;

    /// <summary>Gets a best-effort parsed <see cref="JsonObject"/> of <see cref="PartialArgumentsJson"/> when valid JSON.</summary>
    public JsonObject? PartialArguments { get; } = partialArguments;

    /// <summary>Gets a value indicating whether the argument delta stream has completed.</summary>
    public bool IsFinal { get; } = isFinal;
}
