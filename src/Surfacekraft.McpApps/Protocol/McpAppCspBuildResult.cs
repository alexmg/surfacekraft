namespace Surfacekraft.McpApps;

/// <summary>
/// Result of building a validated Content Security Policy and iframe permission allowlist for an MCP App resource.
/// </summary>
/// <param name="Policy">Strict Content-Security-Policy header/meta string ready for the sandboxed iframe.</param>
/// <param name="AllowedPermissions">Validated iframe <c>allow</c> permission tokens.</param>
/// <param name="Issues">Validation errors or warnings encountered while sanitizing declared metadata.</param>
public sealed record McpAppCspBuildResult(
    string Policy,
    IReadOnlyList<string> AllowedPermissions,
    IReadOnlyList<McpAppValidationIssue> Issues)
{
    /// <summary>Gets a value indicating whether any blocking validation error was recorded.</summary>
    public bool HasErrors => Issues.Any(i => i.Severity == McpAppValidationSeverity.Error);
}
