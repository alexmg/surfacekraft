
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Represents a variable or data-path assignment statement (<c>name = expr</c> or <c>$path = expr</c>).
/// </summary>
/// <param name="Target">The variable identifier or normalized data path being assigned.</param>
/// <param name="IsPathTarget"><see langword="true"/> if the assignment targets a <c>$path</c>; otherwise <see langword="false"/>.</param>
/// <param name="Value">The right-hand side AST expression value.</param>
public sealed record AssignmentStatement(
    string Target,
    bool IsPathTarget,
    object? Value) : StatementNode;
