using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 scrollable container component that arranges static or data-template child components in a sequence.</summary>
public class List : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="List"/> instance for deserialization or subclassing.</summary>
    protected List()
    {
        Children = null!;
    }

    /// <summary>Initializes a new <see cref="List"/> component.</summary>
    /// <param name="children">Static child components or a data-bound template generating list items.</param>
    /// <param name="direction">Optional layout direction; defaults to <see cref="ListDirection.Vertical"/>.</param>
    /// <param name="align">Optional cross-axis alignment; defaults to <see cref="ListAlign.Stretch"/>.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public List(
        ChildList children,
        OpenEnum<ListDirection>? direction = null,
        OpenEnum<ListAlign>? align = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Direction = direction ?? ListDirection.Vertical;
        Align = align ?? ListAlign.Stretch;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "List";

    /// <summary>The list items, specified as an explicit child list or a template bound to an array.</summary>
    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 1)]
    public ChildList Children { get; set; }

    /// <summary>The direction in which items are laid out; defaults to <see cref="ListDirection.Vertical"/>.</summary>
    [BuilderProperty("direction", Order = 2)]
    public OpenEnum<ListDirection>? Direction { get; set; } = ListDirection.Vertical;

    /// <summary>How items are aligned perpendicular to the list direction; defaults to <see cref="ListAlign.Stretch"/>.</summary>
    [BuilderProperty("align", Order = 3)]
    public OpenEnum<ListAlign>? Align { get; set; } = ListAlign.Stretch;

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates a <see cref="List"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="List"/> instance.</returns>
    public static List FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<List>(json, options);
}
