using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 multi-child slot accepting either a static list of child components
/// or a <see cref="DynamicChildList"/> collection template.
/// </summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(ChildList), nameof(Create))]
public sealed class ChildList : IBuilderValue, IEnumerable<A2ui.AgentSdk.Builder.ComponentBuilderNode>
{
    public IReadOnlyList<A2ui.AgentSdk.Builder.ComponentBuilderNode>? StaticChildren { get; }
    public DynamicChildList? Dynamic { get; }

    public ChildList(IEnumerable<A2ui.AgentSdk.Builder.ComponentBuilderNode> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        StaticChildren = children.ToList();
    }

    public ChildList(DynamicChildList dynamicChildren)
    {
        ArgumentNullException.ThrowIfNull(dynamicChildren);
        Dynamic = dynamicChildren;
    }

    public static ChildList Create(ReadOnlySpan<A2ui.AgentSdk.Builder.ComponentBuilderNode> children) =>
        new(children.ToArray());

    public IEnumerator<A2ui.AgentSdk.Builder.ComponentBuilderNode> GetEnumerator() =>
        (StaticChildren ?? []).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public static implicit operator ChildList(A2ui.AgentSdk.Builder.ComponentBuilderNode[] children) => new(children);
    public static implicit operator ChildList(List<A2ui.AgentSdk.Builder.ComponentBuilderNode> children) => new(children);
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

    public static ChildList FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonArray arr)
        {
            var list = new List<A2ui.AgentSdk.Builder.ComponentBuilderNode>(arr.Count);
            for (var i = 0; i < arr.Count; i++)
            {
                var item = arr[i] ?? throw new A2uiValidationError($"ChildList[{i}] cannot be null.");
                list.Add(BuilderSerializer.DeserializeComponentNode(
                    item,
                    typeof(A2ui.AgentSdk.Builder.ComponentBuilderNode),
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
