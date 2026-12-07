using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 scrollable list layout component arranging children vertically or horizontally.</summary>
public class List : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="List"/> class for deserialization.</summary>
    protected List()
    {
        Children = null!;
    }

    /// <summary>Initializes a new <see cref="List"/> component.</summary>
    /// <param name="children">The child components or dynamic child list template.</param>
    /// <param name="direction">Optional layout direction; defaults to <see cref="ListDirection.Vertical"/>.</param>
    /// <param name="align">Optional cross-axis alignment; defaults to <see cref="ListAlign.Stretch"/>.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    public List(
        ChildList children,
        OpenEnum<ListDirection>? direction = null,
        OpenEnum<ListAlign>? align = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Direction = direction ?? ListDirection.Vertical;
        Align = align ?? ListAlign.Stretch;
        Weight = weight;
        Accessibility = accessibility;
    }

    /// <inheritdoc />
    public override string Component => "List";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The static list or dynamic template defining the list's items.</summary>
    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 2)]
    public ChildList Children { get; set; }

    /// <summary>The direction in which list items are laid out; defaults to <see cref="ListDirection.Vertical"/>.</summary>
    [BuilderProperty("direction", Order = 3)]
    public OpenEnum<ListDirection>? Direction { get; set; } = ListDirection.Vertical;

    /// <summary>Cross-axis alignment of list items; defaults to <see cref="ListAlign.Stretch"/>.</summary>
    [BuilderProperty("align", Order = 4)]
    public OpenEnum<ListAlign>? Align { get; set; } = ListAlign.Stretch;

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 5)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates a <see cref="List"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="List"/> instance.</returns>
    public static List FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<List>(json, options);
}
