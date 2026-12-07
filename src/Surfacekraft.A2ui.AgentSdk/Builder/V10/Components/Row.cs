using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 layout container component that arranges child components horizontally.</summary>
public class Row : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Row"/> instance for deserialization or subclassing.</summary>
    protected Row()
    {
        Children = null!;
    }

    /// <summary>Initializes a new <see cref="Row"/> component.</summary>
    /// <param name="children">Static child components or a data-bound template generating row children.</param>
    /// <param name="justify">Optional horizontal main-axis distribution; defaults to <see cref="FlexJustify.Start"/>.</param>
    /// <param name="align">Optional vertical cross-axis alignment; defaults to <see cref="FlexAlign.Stretch"/>.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a parent <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Row(
        ChildList children,
        OpenEnum<FlexJustify>? justify = null,
        OpenEnum<FlexAlign>? align = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Justify = justify ?? FlexJustify.Start;
        Align = align ?? FlexAlign.Stretch;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Row";

    /// <summary>The child components laid out horizontally, either as an explicit list or a data-bound template.</summary>
    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 1)]
    public ChildList Children { get; set; }

    /// <summary>How children are distributed along the horizontal main axis; defaults to <see cref="FlexJustify.Start"/>.</summary>
    [BuilderProperty("justify", Order = 2)]
    public OpenEnum<FlexJustify>? Justify { get; set; } = FlexJustify.Start;

    /// <summary>How children are aligned along the vertical cross axis; defaults to <see cref="FlexAlign.Stretch"/>.</summary>
    [BuilderProperty("align", Order = 3)]
    public OpenEnum<FlexAlign>? Align { get; set; } = FlexAlign.Stretch;

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates a <see cref="Row"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Row"/> instance.</returns>
    public static Row FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Row>(json, options);
}
