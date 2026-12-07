using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 layout component that arranges its children vertically.</summary>
public class Column : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="Column"/> class for deserialization.</summary>
    protected Column()
    {
        Children = null!;
    }

    /// <summary>Initializes a new <see cref="Column"/> layout component.</summary>
    /// <param name="children">The child components or dynamic child list template.</param>
    /// <param name="justify">Optional main-axis (vertical) arrangement of children; defaults to <see cref="FlexJustify.Start"/>.</param>
    /// <param name="align">Optional cross-axis (horizontal) alignment of children; defaults to <see cref="FlexAlign.Stretch"/>.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    public Column(
        ChildList children,
        OpenEnum<FlexJustify>? justify = null,
        OpenEnum<FlexAlign>? align = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Justify = justify ?? FlexJustify.Start;
        Align = align ?? FlexAlign.Stretch;
        Weight = weight;
        Accessibility = accessibility;
    }

    /// <inheritdoc />
    public override string Component => "Column";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The static list or dynamic template defining the column's children.</summary>
    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 2)]
    public ChildList Children { get; set; }

    /// <summary>Arrangement of children along the vertical main axis; defaults to <see cref="FlexJustify.Start"/>.</summary>
    [BuilderProperty("justify", Order = 3)]
    public OpenEnum<FlexJustify>? Justify { get; set; } = FlexJustify.Start;

    /// <summary>Alignment of children along the horizontal cross axis; defaults to <see cref="FlexAlign.Stretch"/>.</summary>
    [BuilderProperty("align", Order = 4)]
    public OpenEnum<FlexAlign>? Align { get; set; } = FlexAlign.Stretch;

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 5)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates a <see cref="Column"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Column"/> instance.</returns>
    public static Column FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Column>(json, options);
}
