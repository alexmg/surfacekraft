
namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Collection builder enabling C# collection expressions for <see cref="DynamicList{TItem}"/>.</summary>
public static class DynamicListBuilder
{
    public static DynamicList<TItem> Create<TItem>(ReadOnlySpan<TItem> items) => new(items.ToArray());
}
