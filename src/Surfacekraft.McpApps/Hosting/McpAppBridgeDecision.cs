namespace Surfacekraft.McpApps;

/// <summary>
/// Authorization decision produced by <see cref="McpAppBridgePolicy"/>.
/// </summary>
/// <param name="Kind">Whether the request is allowed, denied, or requires user confirmation.</param>
/// <param name="Reason">Human-readable reason when denied or awaiting confirmation.</param>
public sealed record McpAppBridgeDecision(
    McpAppBridgeDecisionKind Kind,
    string? Reason = null)
{
    /// <summary>Shared allow decision.</summary>
    public static McpAppBridgeDecision Allowed { get; } = new(McpAppBridgeDecisionKind.Allow);

    /// <summary>Creates a confirmation-required decision.</summary>
    public static McpAppBridgeDecision ConfirmationRequired(string reason) =>
        new(McpAppBridgeDecisionKind.RequireConfirmation, reason);

    /// <summary>Creates a deny decision.</summary>
    public static McpAppBridgeDecision Denied(string reason) =>
        new(McpAppBridgeDecisionKind.Deny, reason);
}
