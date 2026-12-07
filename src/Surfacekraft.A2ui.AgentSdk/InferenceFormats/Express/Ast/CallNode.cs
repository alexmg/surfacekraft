
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Represents a component, function, or directive call node in the A2UI Express AST.
/// </summary>
/// <param name="Name">The component, function, or directive name.</param>
/// <param name="Args">Positional argument AST values.</param>
/// <param name="Kwargs">Keyword argument AST values keyed by parameter name.</param>
public sealed record CallNode(
    string Name,
    List<object?> Args,
    Dictionary<string, object?> Kwargs) : ExpressNode;
