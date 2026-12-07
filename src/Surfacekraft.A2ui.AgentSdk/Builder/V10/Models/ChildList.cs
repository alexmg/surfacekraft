using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 multi-child slot accepting either a static list of child components
/// or a <see cref="DynamicChildList"/> collection template.
/// </summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(ChildList), nameof(Create))]
public sealed class ChildList : IBuilderValue, IEnumerable<Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode>
{
    /// <summary>Fixed list of child components, if constructed from static children.</summary>
    public IReadOnlyList<Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode>? StaticChildren { get; }

    /// <summary>Template definition generating children dynamically from a data model array, if configured.</summary>
    public DynamicChildList? Dynamic { get; }

    /// <summary>Initializes a new <see cref="ChildList"/> from a static sequence of child components.</summary>
    /// <param name="children">The child components in display order.</param>
    public ChildList(IEnumerable<Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        StaticChildren = children.ToList();
    }

    /// <summary>Initializes a new <see cref="ChildList"/> from a <see cref="DynamicChildList"/> template.</summary>
    /// <param name="dynamicChildren">The dynamic child template binding.</param>
    public ChildList(DynamicChildList dynamicChildren)
    {
        ArgumentNullException.ThrowIfNull(dynamicChildren);
        Dynamic = dynamicChildren;
    }

    /// <summary>Collection-expression factory method creating a <see cref="ChildList"/> from a span of child components.</summary>
    /// <param name="children">The child components.</param>
    /// <returns>A new <see cref="ChildList"/> containing <paramref name="children"/>.</returns>
    public static ChildList Create(ReadOnlySpan<Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode> children) =>
        new(children.ToArray());

    /// <inheritdoc />
    public IEnumerator<Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode> GetEnumerator() =>
        (StaticChildren ?? []).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Implicitly converts an array of child components to a <see cref="ChildList"/>.</summary>
    /// <param name="children">The child component array.</param>
    /// <returns>A <see cref="ChildList"/> wrapping <paramref name="children"/>.</returns>
    public static implicit operator ChildList(Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode[] children) => new(children);

    /// <summary>Implicitly converts a list of child components to a <see cref="ChildList"/>.</summary>
    /// <param name="children">The child component list.</param>
    /// <returns>A <see cref="ChildList"/> wrapping <paramref name="children"/>.</returns>
    public static implicit operator ChildList(List<Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode> children) => new(children);

    /// <summary>Implicitly converts a <see cref="DynamicChildList"/> template to a <see cref="ChildList"/>.</summary>
    /// <param name="dynamicChildren">The dynamic child template.</param>
    /// <returns>A <see cref="ChildList"/> wrapping <paramref name="dynamicChildren"/>.</returns>
    public static implicit operator ChildList(DynamicChildList dynamicChildren) => new(dynamicChildren);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (Dynamic is not null)
        {
            return Dynamic.SerializeToJson(context);
        }

        var arr = new JsonArray();
        foreach (var child in StaticChildren!)
        {
            arr.Add(ComponentTreeFlattener.SerializeValue(child, context));
        }
        return arr;
    }

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
        if (Dynamic is not null)
        {
            Dynamic.ScanChildSlots(context);
            return;
        }

        foreach (var child in StaticChildren!)
        {
            ComponentTreeFlattener.EmitComponent(child, context);
        }
    }

    /// <summary>Deserializes and validates a <see cref="ChildList"/> from a JSON array or template object.</summary>
    /// <param name="node">The wire-format JSON array of component IDs/nodes or <see cref="DynamicChildList"/> object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="ChildList"/> instance.</returns>
    public static ChildList FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonArray arr)
        {
            var list = new List<Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode>(arr.Count);
            for (var i = 0; i < arr.Count; i++)
            {
                var item = arr[i] ?? throw new A2uiValidationError($"ChildList[{i}] cannot be null.");
                list.Add(BuilderSerializer.DeserializeComponentNode(
                    item,
                    typeof(Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode),
                    opts,
                    typeof(ChildList),
                    $"children[{i}]"));
            }
            return new ChildList(list);
        }

        if (node is JsonObject obj)
        {
            return new ChildList(DynamicChildList.FromJson(obj, opts));
        }

        throw new A2uiValidationError("Expected array of child components or DynamicChildList object.");
    }
}
