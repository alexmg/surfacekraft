using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Defines a tab with a <see cref="Title"/> and a <see cref="Child"/> component (v1.0).</summary>
public sealed class TabItem : BuilderBaseModel
{
    internal TabItem()
    {
        Title = null!;
        Child = null!;
    }

    /// <summary>Initializes a new <see cref="TabItem"/>.</summary>
    /// <param name="title">The display title of the tab.</param>
    /// <param name="child">The <see cref="Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode"/> displayed when this tab is active.</param>
    public TabItem(DynamicString title, Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode child)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(child);
        Title = title;
        Child = child;
    }

    /// <summary>The display title of the tab.</summary>
    [BuilderProperty("title", Required = true, Order = 0)]
    public DynamicString Title { get; set; }

    /// <summary>The child component rendered inside the tab panel.</summary>
    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode Child { get; set; }

    /// <summary>Deserializes and validates a <see cref="TabItem"/> from JSON.</summary>
    /// <param name="json">The JSON object representing the tab item.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="TabItem"/> instance.</returns>
    public static TabItem FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TabItem>(json, options);
}
