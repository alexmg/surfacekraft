namespace Surfacekraft.McpApps;

/// <summary>
/// Structured diagnostic produced when validating MCP App metadata, CSP policies, HTML payloads, or bridge requests.
/// </summary>
/// <param name="Code">Stable diagnostic code (for example, <c>MCPAPP001</c>–<c>MCPAPP005</c>).</param>
/// <param name="Severity">Issue severity (<see cref="McpAppValidationSeverity.Error"/> or <see cref="McpAppValidationSeverity.Warning"/>).</param>
/// <param name="Message">Human-readable explanation of the diagnostic.</param>
public sealed record McpAppValidationIssue(
    string Code,
    McpAppValidationSeverity Severity,
    string Message);
