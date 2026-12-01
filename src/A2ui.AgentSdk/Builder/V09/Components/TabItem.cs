using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Defines a tab with a <see cref="Title"/> and a <see cref="Child"/> component.</summary>
public sealed class TabItem : BuilderBaseModel
{
    internal TabItem()
    {
        Title = null!;
        Child = null!;
    }

    public TabItem(DynamicString title, ComponentBuilderNode child)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(child);
        Title = title;
        Child = child;
    }

    [BuilderProperty("title", Required = true, Order = 0)]
    public DynamicString Title { get; set; }

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public ComponentBuilderNode Child { get; set; }

    public static TabItem FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TabItem>(json, options);
}
