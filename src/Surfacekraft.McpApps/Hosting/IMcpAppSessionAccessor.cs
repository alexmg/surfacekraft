namespace Surfacekraft.McpApps;

/// <summary>
/// Resolves an opaque session/principal scope key for the current execution context so MCP App
/// registrations and confirmation tokens can be bound to the owning user or session.
/// Returning <see langword="null"/> indicates an unscoped/anonymous local session.
/// </summary>
public interface IMcpAppSessionAccessor
{
    /// <summary>Gets the current session or principal scope key, or <see langword="null"/> when unscoped.</summary>
    string? GetCurrentSessionKey();
}
