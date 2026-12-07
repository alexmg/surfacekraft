using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Defines a tab with a <see cref="Title"/> and a <see cref="Child"/> component.</summary>
public sealed class TabItem : BuilderBaseModel
{
    internal TabItem()
    {
        Title = null!;
        Child = null!;
    }

    /// <summary>Initializes a new <see cref="TabItem"/>.</summary>
    /// <param name="title">The tab title.</param>
    /// <param name="child">The child component rendered when this tab is active.</param>
    public TabItem(DynamicString title, ComponentBuilderNode child)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(child);
        Title = title;
        Child = child;
    }

    /// <summary>The tab title.</summary>
    [BuilderProperty("title", Required = true, Order = 0)]
    public DynamicString Title { get; set; }

    /// <summary>The child component rendered when this tab is selected.</summary>
    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public ComponentBuilderNode Child { get; set; }

    /// <summary>Deserializes and validates a <see cref="TabItem"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="TabItem"/> instance.</returns>
    public static TabItem FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TabItem>(json, options);
}
