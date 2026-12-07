
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Represents an inline validation check call (<c>@name(...)</c> or <c>checks=[...]</c>) in the A2UI Express AST.
/// </summary>
/// <param name="Name">The validation check or rule name.</param>
/// <param name="Args">Positional argument AST values passed to the check.</param>
public sealed record CheckNode(
    string Name,
    List<object?> Args) : ExpressNode;
