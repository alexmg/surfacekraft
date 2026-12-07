using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 component displaying a standard catalog icon or custom SVG path icon.</summary>
public class Icon : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Icon"/> instance for deserialization or subclassing.</summary>
    protected Icon()
    {
        Name = null!;
    }

    /// <summary>Initializes a new <see cref="Icon"/> component.</summary>
    /// <param name="name">The icon name, custom SVG path descriptor, data binding, or function call.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Icon(
        IconNameValue name,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Id = id;
        Name = name;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Icon";

    /// <summary>The icon to display (standard <see cref="IconName"/>, <see cref="IconNameSvgPath"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>).</summary>
    [BuilderProperty("name", Required = true, Order = 1)]
    public IconNameValue Name { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates an <see cref="Icon"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Icon"/> instance.</returns>
    public static Icon FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Icon>(json, options);
}
