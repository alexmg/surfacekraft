namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Result of evaluating <see cref="IntelligentUiHostFunctionPolicy"/> for a sandbox remote function invocation.
/// </summary>
public sealed record IntelligentUiHostFunctionDecision(
    IntelligentUiHostFunctionDecisionKind Kind,
    string? Reason = null)
{
    /// <summary>Shared allow decision.</summary>
    public static IntelligentUiHostFunctionDecision Allow { get; } =
        new(IntelligentUiHostFunctionDecisionKind.Allow);

    /// <summary>Creates a confirmation-required decision.</summary>
    public static IntelligentUiHostFunctionDecision RequireConfirmation(string reason) =>
        new(IntelligentUiHostFunctionDecisionKind.RequireConfirmation, reason);

    /// <summary>Creates a deny decision.</summary>
    public static IntelligentUiHostFunctionDecision Deny(string reason) =>
        new(IntelligentUiHostFunctionDecisionKind.Deny, reason);
}
