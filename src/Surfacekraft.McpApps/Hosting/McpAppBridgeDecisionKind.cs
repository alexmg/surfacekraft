namespace Surfacekraft.McpApps;

/// <summary>
/// Authorization outcome returned by <see cref="McpAppBridgePolicy"/> for a guest-initiated bridge request.
/// </summary>
public enum McpAppBridgeDecisionKind
{
    /// <summary>Request is permitted to execute immediately.</summary>
    Allow = 0,

    /// <summary>Request requires explicit user confirmation before execution.</summary>
    RequireConfirmation = 1,

    /// <summary>Request is blocked by host policy.</summary>
    Deny = 2,
}
