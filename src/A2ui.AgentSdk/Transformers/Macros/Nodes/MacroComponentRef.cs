
namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Sentinel representing an external component already on the surface (slot boundary).
/// Flattening emits only its string <see cref="MacroNode.Id"/> and never redefines or namespaces it.
/// </summary>
public sealed class MacroComponentRef : MacroNode
{
    public MacroComponentRef(string id)
        : base("__ref__", id: id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
    }
}
