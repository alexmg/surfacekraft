
namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Sentinel representing an external component already on the surface (slot boundary).
/// Flattening emits only its string <see cref="MacroNode.Id"/> and never redefines or namespaces it.
/// </summary>
public sealed class MacroComponentRef : MacroNode
{
    /// <summary>Initializes a new <see cref="MacroComponentRef"/> referencing an existing component <paramref name="id"/>.</summary>
    public MacroComponentRef(string id)
        : base("__ref__", id: id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
    }
}
