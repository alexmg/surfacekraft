namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Authorization decision returned by <see cref="IntelligentUiHostFunctionPolicy"/>.
/// </summary>
public enum IntelligentUiHostFunctionDecisionKind
{
    /// <summary>Invoke the host function immediately.</summary>
    Allow,

    /// <summary>Pause and require explicit user confirmation bound to a single-use server token.</summary>
    RequireConfirmation,

    /// <summary>Deny execution.</summary>
    Deny,
}
