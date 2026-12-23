namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Severity level for an <see cref="OpenGenUiValidationIssue"/>.
/// </summary>
public enum OpenGenUiValidationSeverity
{
    /// <summary>Non-fatal quality or compatibility warning.</summary>
    Warning = 0,

    /// <summary>Contract violation that may break rendering or sandbox execution.</summary>
    Error = 1,
}
