using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 tabbed container component displaying one <see cref="TabItem"/> panel at a time.</summary>
public class Tabs : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="Tabs"/> class for deserialization.</summary>
    protected Tabs()
    {
        Items = [];
    }

    /// <summary>Initializes a new <see cref="Tabs"/> component.</summary>
    /// <param name="tabs">The tab definitions, each pairing a title with a child component.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    public Tabs(
        IEnumerable<TabItem> tabs,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        Id = id;
        Items = tabs.ToList();
        Weight = weight;
        Accessibility = accessibility;
    }

    /// <inheritdoc />
    public override string Component => "Tabs";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The list of tab definitions displayed by this component.</summary>
    [BuilderProperty("tabs", Required = true, Order = 2)]
    public IReadOnlyList<TabItem> Items { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates a <see cref="Tabs"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Tabs"/> instance.</returns>
    public static Tabs FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Tabs>(json, options);
}
