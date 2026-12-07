
namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Collection builder enabling C# collection expressions for <see cref="DynamicList{TItem}"/>.</summary>
public static class DynamicListBuilder
{
    /// <summary>Creates a <see cref="DynamicList{TItem}"/> from a span of items.</summary>
    /// <typeparam name="TItem">The element type of the list.</typeparam>
    /// <param name="items">The literal items.</param>
    /// <returns>A new <see cref="DynamicList{TItem}"/>.</returns>
    public static DynamicList<TItem> Create<TItem>(ReadOnlySpan<TItem> items) => new(items.ToArray());
}
