
namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Collection builder enabling C# collection expressions for <see cref="DynamicList{TItem}"/>.</summary>
public static class DynamicListBuilder
{
    /// <summary>Creates a <see cref="DynamicList{TItem}"/> from a span of literal items.</summary>
    /// <typeparam name="TItem">The element type of the list.</typeparam>
    /// <param name="items">The items to include in the list.</param>
    /// <returns>A new <see cref="DynamicList{TItem}"/> containing <paramref name="items"/>.</returns>
    public static DynamicList<TItem> Create<TItem>(ReadOnlySpan<TItem> items) => new(items.ToArray());
}
