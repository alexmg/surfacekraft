using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 layout component that arranges its children vertically.</summary>
public class Column : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Column"/> instance for deserialization or subclassing.</summary>
    protected Column()
    {
        Children = null!;
    }

    /// <summary>Initializes a new <see cref="Column"/> layout component.</summary>
    /// <param name="children">The child components or dynamic child template.</param>
    /// <param name="justify">Optional main-axis (vertical) distribution of children (defaults to <see cref="FlexJustify.Start"/>).</param>
    /// <param name="align">Optional cross-axis (horizontal) alignment of children (defaults to <see cref="FlexAlign.Stretch"/>).</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a parent <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Column(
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
    public override string Component => "Column";

    /// <summary>Static list of child components or dynamic child list template.</summary>
    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 1)]
    public ChildList Children { get; set; }

    /// <summary>Main-axis (vertical) arrangement of children (defaults to <see cref="FlexJustify.Start"/>).</summary>
    [BuilderProperty("justify", Order = 2)]
    public OpenEnum<FlexJustify>? Justify { get; set; } = FlexJustify.Start;

    /// <summary>Cross-axis (horizontal) alignment of children (defaults to <see cref="FlexAlign.Stretch"/>).</summary>
    [BuilderProperty("align", Order = 3)]
    public OpenEnum<FlexAlign>? Align { get; set; } = FlexAlign.Stretch;

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates a <see cref="Column"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Column"/> instance.</returns>
    public static Column FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Column>(json, options);
}
