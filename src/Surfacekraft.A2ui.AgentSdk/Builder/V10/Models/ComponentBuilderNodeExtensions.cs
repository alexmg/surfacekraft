using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Fluent typed extension methods for v1.0 <see cref="ComponentBuilderNode"/> instances.</summary>
public static class ComponentBuilderNodeExtensions
{
    /// <summary>Attaches or updates a UAX #31 vendor extension entry with a JSON value on <paramref name="node"/>.</summary>
    /// <typeparam name="TNode">The concrete <see cref="ComponentBuilderNode"/> type.</typeparam>
    /// <param name="node">The component builder node to modify.</param>
    /// <param name="key">The UAX #31 Unicode identifier extension key.</param>
    /// <param name="value">The JSON value to associate with <paramref name="key"/>.</param>
    /// <returns>The same <paramref name="node"/> instance for fluent chaining.</returns>
    public static TNode WithExtension<TNode>(this TNode node, string key, JsonNode? value)
        where TNode : ComponentBuilderNode
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetExtension(key, value);
        return node;
    }

    /// <summary>Attaches or updates a UAX #31 vendor extension entry with a CLR value on <paramref name="node"/>.</summary>
    /// <typeparam name="TNode">The concrete <see cref="ComponentBuilderNode"/> type.</typeparam>
    /// <param name="node">The component builder node to modify.</param>
    /// <param name="key">The UAX #31 Unicode identifier extension key.</param>
    /// <param name="value">The CLR value to serialize and associate with <paramref name="key"/>.</param>
    /// <returns>The same <paramref name="node"/> instance for fluent chaining.</returns>
    public static TNode WithExtension<TNode>(this TNode node, string key, object? value)
        where TNode : ComponentBuilderNode
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetExtension(key, value);
        return node;
    }
}
