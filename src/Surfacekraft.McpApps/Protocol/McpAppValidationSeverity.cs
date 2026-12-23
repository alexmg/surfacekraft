namespace Surfacekraft.McpApps;

/// <summary>
/// Severity level for an <see cref="McpAppValidationIssue"/>.
/// </summary>
public enum McpAppValidationSeverity
{
    /// <summary>Non-fatal warning (for example, an invalid CSP origin or unsupported permission was stripped).</summary>
    Warning = 0,

    /// <summary>Blocking error that prevents safe MCP App rendering or bridge execution.</summary>
    Error = 1,
}
