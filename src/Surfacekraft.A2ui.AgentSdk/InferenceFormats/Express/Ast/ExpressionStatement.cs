
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Represents a standalone top-level expression statement (such as a directive or action call).
/// </summary>
/// <param name="Expression">The standalone AST expression value.</param>
public sealed record ExpressionStatement(object? Expression) : StatementNode;
