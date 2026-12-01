using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Fluent typed extension methods for v1.0 <see cref="ComponentBuilderNode"/> instances.</summary>
public static class ComponentBuilderNodeExtensions
{
    public static TNode WithExtension<TNode>(this TNode node, string key, JsonNode? value)
        where TNode : ComponentBuilderNode
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetExtension(key, value);
        return node;
    }

    public static TNode WithExtension<TNode>(this TNode node, string key, object? value)
        where TNode : ComponentBuilderNode
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetExtension(key, value);
        return node;
    }
}
