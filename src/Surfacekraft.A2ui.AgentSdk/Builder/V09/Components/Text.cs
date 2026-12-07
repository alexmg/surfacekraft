using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 component that displays text content with an optional typographic variant.</summary>
public class Text : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="Text"/> class for deserialization.</summary>
    protected Text()
    {
        TextValue = null!;
    }

    /// <summary>Initializes a new <see cref="Text"/> component.</summary>
    /// <param name="text">The text content to display (supports simple Markdown formatting).</param>
    /// <param name="variant">Optional base text style hint; defaults to <see cref="TextVariant.Body"/>.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    public Text(
        DynamicString text,
        OpenEnum<TextVariant>? variant = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Id = id;
        TextValue = text;
        Variant = variant ?? TextVariant.Body;
        Weight = weight;
        Accessibility = accessibility;
    }

    /// <inheritdoc />
    public override string Component => "Text";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The text content to display.</summary>
    [BuilderProperty("text", Required = true, Order = 2)]
    public DynamicString TextValue { get; set; }

    /// <summary>A hint for the base text style; defaults to <see cref="TextVariant.Body"/>.</summary>
    [BuilderProperty("variant", Order = 3)]
    public OpenEnum<TextVariant>? Variant { get; set; } = TextVariant.Body;

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 4)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates a <see cref="Text"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Text"/> instance.</returns>
    public static Text FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Text>(json, options);
}
