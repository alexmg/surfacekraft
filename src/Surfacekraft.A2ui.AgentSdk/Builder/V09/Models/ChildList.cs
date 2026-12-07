using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>
/// A2UI v0.9 multi-child slot accepting either a static list of <see cref="ComponentBuilderNode"/>
/// children or a <see cref="DynamicChildList"/> collection template.
/// </summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(ChildList), nameof(Create))]
public sealed class ChildList : IBuilderValue, IEnumerable<ComponentBuilderNode>
{
    /// <summary>The static list of child components, or <see langword="null"/> when backed by a <see cref="DynamicChildList"/>.</summary>
    public IReadOnlyList<ComponentBuilderNode>? StaticChildren { get; }

    /// <summary>The dynamic collection template, or <see langword="null"/> when backed by a static list.</summary>
    public DynamicChildList? Dynamic { get; }

    /// <summary>Initializes a <see cref="ChildList"/> from a static sequence of child components.</summary>
    /// <param name="children">The static child components.</param>
    public ChildList(IEnumerable<ComponentBuilderNode> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        StaticChildren = children.ToList();
    }

    /// <summary>Initializes a <see cref="ChildList"/> from a dynamic child list template.</summary>
    /// <param name="dynamicChildren">The template and data path used to generate children.</param>
    public ChildList(DynamicChildList dynamicChildren)
    {
        ArgumentNullException.ThrowIfNull(dynamicChildren);
        Dynamic = dynamicChildren;
    }

    /// <summary>Creates a <see cref="ChildList"/> from a span of child components (used by C# collection expressions).</summary>
    /// <param name="children">The child components.</param>
    /// <returns>A new static <see cref="ChildList"/>.</returns>
    public static ChildList Create(ReadOnlySpan<ComponentBuilderNode> children) => new(children.ToArray());

    /// <inheritdoc />
    public IEnumerator<ComponentBuilderNode> GetEnumerator() => (StaticChildren ?? []).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Implicitly converts a component array to a <see cref="ChildList"/>.</summary>
    /// <param name="children">The static child components.</param>
    public static implicit operator ChildList(ComponentBuilderNode[] children) => new(children);

    /// <summary>Implicitly converts a component list to a <see cref="ChildList"/>.</summary>
    /// <param name="children">The static child components.</param>
    public static implicit operator ChildList(List<ComponentBuilderNode> children) => new(children);

    /// <summary>Implicitly converts a <see cref="DynamicChildList"/> to a <see cref="ChildList"/>.</summary>
    /// <param name="dynamicChildren">The dynamic child list template.</param>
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

    /// <summary>Deserializes and validates a <see cref="ChildList"/> from a wire JSON array or <see cref="DynamicChildList"/> object.</summary>
    /// <param name="node">The wire-format JSON node.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="ChildList"/> instance.</returns>
    public static ChildList FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonArray arr)
        {
            var list = new List<ComponentBuilderNode>(arr.Count);
            for (var i = 0; i < arr.Count; i++)
            {
                var item = arr[i] ?? throw new A2uiValidationError($"ChildList[{i}] cannot be null.");
                list.Add(BuilderSerializer.DeserializeComponentNode(
                    item,
                    typeof(ComponentBuilderNode),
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
