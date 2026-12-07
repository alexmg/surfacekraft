
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Represents a dynamic data-binding path reference (<c>$path</c>) in the A2UI Express AST.
/// </summary>
/// <param name="Path">The normalized path without the leading <c>$</c>.</param>
public sealed record PathNode(string Path) : ExpressNode;
