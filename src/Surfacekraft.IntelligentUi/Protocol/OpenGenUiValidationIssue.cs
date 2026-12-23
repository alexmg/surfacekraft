namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Describes a static validation finding on an <see cref="OpenGenUiPayload"/>.
/// </summary>
/// <param name="Code">Stable diagnostic identifier (for example, <c>OGUI001</c>).</param>
/// <param name="Message">Human-readable description of the finding.</param>
/// <param name="Severity">Severity level of the finding.</param>
public sealed record OpenGenUiValidationIssue(
    string Code,
    string Message,
    OpenGenUiValidationSeverity Severity);
