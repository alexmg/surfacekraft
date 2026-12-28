using Microsoft.Extensions.AI;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// <see cref="AIContent"/> emitted by <see cref="IntelligentUiChatClient"/> reporting static sandbox
/// guardrail findings from <see cref="IntelligentUiValidator"/>.
/// </summary>
public sealed class IntelligentUiValidationContent(
    string toolCallId,
    IReadOnlyList<IntelligentUiValidationIssue> issues) : AIContent
{
    /// <summary>Gets the originating tool call ID.</summary>
    public string ToolCallId { get; } = !string.IsNullOrWhiteSpace(toolCallId)
        ? toolCallId
        : throw new ArgumentException("Tool call ID is required.", nameof(toolCallId));

    /// <summary>Gets the validation issues discovered for the widget payload.</summary>
    public IReadOnlyList<IntelligentUiValidationIssue> Issues { get; } =
        issues ?? throw new ArgumentNullException(nameof(issues));

    /// <summary>Gets a value indicating whether any finding has <see cref="IntelligentUiValidationSeverity.Error"/> severity.</summary>
    public bool HasErrors => Issues.Any(static i => i.Severity == IntelligentUiValidationSeverity.Error);
}
