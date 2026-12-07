using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 text display component supporting simple inline Markdown formatting (without HTML, images, or links).
/// </summary>
public class Text : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Text"/> instance for deserialization or subclassing.</summary>
    protected Text()
    {
        TextValue = null!;
    }

    /// <summary>Initializes a new <see cref="Text"/> component.</summary>
    /// <param name="text">The text content to display.</param>
    /// <param name="variant">Optional typographic style variant; defaults to <see cref="TextVariant.Body"/>.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Text(
        DynamicString text,
        OpenEnum<TextVariant>? variant = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Id = id;
        TextValue = text;
        Variant = variant ?? TextVariant.Body;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Text";

    /// <summary>The text content to display (serialized as <c>text</c>).</summary>
    [BuilderProperty("text", Required = true, Order = 1)]
    public DynamicString TextValue { get; set; }

    /// <summary>A hint for the base text style; defaults to <see cref="TextVariant.Body"/>.</summary>
    [BuilderProperty("variant", Order = 2)]
    public OpenEnum<TextVariant>? Variant { get; set; } = TextVariant.Body;

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates a <see cref="Text"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Text"/> instance.</returns>
    public static Text FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Text>(json, options);
}
