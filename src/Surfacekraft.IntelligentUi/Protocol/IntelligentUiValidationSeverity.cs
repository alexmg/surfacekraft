namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Severity level for an <see cref="IntelligentUiValidationIssue"/>.
/// </summary>
public enum IntelligentUiValidationSeverity
{
    /// <summary>Non-fatal quality or compatibility warning.</summary>
    Warning = 0,

    /// <summary>Contract violation that may break rendering or sandbox execution.</summary>
    Error = 1,
}
