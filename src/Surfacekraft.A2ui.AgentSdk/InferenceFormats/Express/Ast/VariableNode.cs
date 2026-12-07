
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Represents a component or variable identifier reference in the A2UI Express AST.
/// </summary>
/// <param name="Name">The referenced identifier name.</param>
public sealed record VariableNode(string Name) : ExpressNode;
