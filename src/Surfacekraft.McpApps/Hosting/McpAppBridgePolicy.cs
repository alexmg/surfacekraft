namespace Surfacekraft.McpApps;

/// <summary>
/// Deny-by-default host mediation policy governing guest-initiated MCP App JSON-RPC requests
/// (<c>tools/call</c>, <c>resources/read</c>, <c>ui/open-link</c>, <c>ui/message</c>, and <c>ui/update-model-context</c>).
/// </summary>
public sealed class McpAppBridgePolicy
{
    /// <summary>
    /// When <see langword="true"/> (default), same-server tools explicitly annotated with <c>readOnlyHint: true</c>
    /// (and not <c>destructiveHint: true</c>) execute without a confirmation prompt; write or unannotated tools
    /// require user confirmation.
    /// </summary>
    public bool AllowReadOnlyToolsAutomatically { get; set; } = true;

    /// <summary>
    /// When <see langword="false"/> (default), a guest MCP App may only call tools and read resources
    /// on the MCP server that originally served the app.
    /// </summary>
    public bool AllowCrossServerCalls { get; set; }

    /// <summary>When <see langword="true"/> (default), guests may invoke <c>resources/read</c> on the owning server.</summary>
    public bool AllowResourcesRead { get; set; } = true;

    /// <summary>When <see langword="false"/> (default), <c>ui/open-link</c> permits only <c>https://</c> URLs.</summary>
    public bool AllowOpenLinkHttp { get; set; }

    /// <summary>When <see langword="true"/> (default), guests may send follow-up turns via <c>ui/message</c>.</summary>
    public bool AllowMessageInjection { get; set; } = true;

    /// <summary>When <see langword="true"/> (default), guests may update bounded model context via <c>ui/update-model-context</c>.</summary>
    public bool AllowModelContextUpdates { get; set; } = true;

    /// <summary>Maximum character budget retained per app from <c>ui/update-model-context</c> (default 4,000).</summary>
    public int MaxModelContextChars { get; set; } = 4_000;

    /// <summary>
    /// Optional explicit tool allowlist entries (either <c>"toolName"</c> or <c>"serverId:toolName"</c>)
    /// permitted to run on the owning server without confirmation.
    /// </summary>
    public ISet<string> ExplicitlyAllowedTools { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Optional explicit tool denylist entries (either <c>"toolName"</c> or <c>"serverId:toolName"</c>)
    /// that are always blocked from guest invocation.
    /// </summary>
    public ISet<string> ExplicitlyDeniedTools { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Evaluates whether a guest-initiated <c>tools/call</c> request is allowed, denied, or requires confirmation.</summary>
    public McpAppBridgeDecision EvaluateToolCall(McpAppToolCallRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(context.ToolName))
        {
            return McpAppBridgeDecision.Denied("Tool name is required.");
        }

        if (!AllowCrossServerCalls &&
            !string.Equals(context.OwningServerId, context.TargetServerId, StringComparison.Ordinal))
        {
            return McpAppBridgeDecision.Denied(
                $"Cross-server tool calls are disabled (app belongs to '{context.OwningServerId}', requested '{context.TargetServerId}').");
        }

        if (!context.IsVisibleToApp)
        {
            return McpAppBridgeDecision.Denied(
                $"Tool '{context.ToolName}' is restricted to model visibility and cannot be invoked by a guest MCP App.");
        }

        var scopedKey = $"{context.TargetServerId}:{context.ToolName}";
        if (ExplicitlyDeniedTools.Contains(context.ToolName) || ExplicitlyDeniedTools.Contains(scopedKey))
        {
            return McpAppBridgeDecision.Denied($"Tool '{context.ToolName}' is denied by host MCP App policy.");
        }

        if (ExplicitlyAllowedTools.Contains(context.ToolName) || ExplicitlyAllowedTools.Contains(scopedKey))
        {
            return McpAppBridgeDecision.Allowed;
        }

        if (AllowReadOnlyToolsAutomatically &&
            context.ReadOnlyHint == true &&
            context.DestructiveHint != true)
        {
            return McpAppBridgeDecision.Allowed;
        }

        if (context.UserConfirmed)
        {
            return McpAppBridgeDecision.Allowed;
        }

        var reason = context.DestructiveHint == true
            ? $"Tool '{context.ToolName}' is marked destructive and requires explicit user confirmation."
            : $"Tool '{context.ToolName}' is not marked read-only and requires explicit user confirmation.";
        return McpAppBridgeDecision.ConfirmationRequired(reason);
    }

    /// <summary>Evaluates whether a guest-initiated <c>resources/read</c> request is permitted.</summary>
    public McpAppBridgeDecision EvaluateResourceRead(string owningServerId, string targetServerId, string? uri)
    {
        if (!AllowResourcesRead)
        {
            return McpAppBridgeDecision.Denied("Guest resource reads are disabled by host policy.");
        }

        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri.Trim(), UriKind.Absolute, out _))
        {
            return McpAppBridgeDecision.Denied("A valid absolute resource URI is required.");
        }

        if (!AllowCrossServerCalls &&
            !string.Equals(owningServerId, targetServerId, StringComparison.Ordinal))
        {
            return McpAppBridgeDecision.Denied(
                $"Cross-server resource reads are disabled (app belongs to '{owningServerId}', requested '{targetServerId}').");
        }

        return McpAppBridgeDecision.Allowed;
    }
}
