using System.Text.Json.Nodes;

namespace Surfacekraft.McpApps;

/// <summary>
/// Normalized result returned by <see cref="IMcpAppHostBackend.CallToolAsync"/>.
/// </summary>
/// <param name="Content">JSON representation of the MCP tool result (typically <c>content</c> / <c>structuredContent</c>).</param>
/// <param name="IsError">Whether the MCP tool reported an error.</param>
/// <param name="ErrorMessage">Optional human-readable error message.</param>
public sealed record McpAppToolExecutionResult(
    JsonNode? Content,
    bool IsError = false,
    string? ErrorMessage = null);
