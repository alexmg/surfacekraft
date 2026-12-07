using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// References an existing surface component by <see cref="ComponentBuilderNode.Id"/> without
/// emitting or namespacing it during flattening
/// (matches upstream <c>a2ui.builder.core.base_node.ComponentRef</c>).
/// </summary>
public sealed class ComponentRef : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="ComponentRef"/> targeting <paramref name="id"/>.</summary>
    public ComponentRef(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new A2uiValidationError("ComponentRef requires a non-empty 'id'.");
        }

        Id = id;
    }

    /// <inheritdoc />
    public override string Component => string.Empty;
}
