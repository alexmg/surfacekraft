using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 numeric slider input component.</summary>
public class Slider : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Slider"/> instance for deserialization or subclassing.</summary>
    protected Slider()
    {
        Value = null!;
    }

    /// <summary>Initializes a new <see cref="Slider"/> component.</summary>
    /// <param name="max">The maximum allowed value.</param>
    /// <param name="value">The current slider value (two-way bound when a <see cref="DataBinding"/>).</param>
    /// <param name="min">Optional minimum allowed value; defaults to <c>0</c>.</param>
    /// <param name="steps">Optional number of discrete step divisions along the slider range.</param>
    /// <param name="label">Optional descriptive label text for the slider.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="checks">Optional client-side validation rules (<c>@checks</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Slider(
        double max,
        DynamicNumber value,
        double? min = 0,
        double? steps = null,
        DynamicString? label = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Max = max;
        Value = value;
        Min = min;
        Steps = steps;
        Label = label;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Slider";

    /// <summary>Label text describing the slider.</summary>
    [BuilderProperty("label", Order = 1)]
    public DynamicString? Label { get; set; }

    /// <summary>The minimum value of the slider; defaults to <c>0</c>.</summary>
    [BuilderProperty("min", Order = 2)]
    public double? Min { get; set; } = 0;

    /// <summary>The maximum value of the slider.</summary>
    [BuilderProperty("max", Required = true, Order = 3)]
    public double Max { get; set; }

    /// <summary>The current value of the slider.</summary>
    [BuilderProperty("value", Required = true, Order = 4)]
    public DynamicNumber Value { get; set; }

    /// <summary>Optional number of discrete step divisions in the slider range.</summary>
    [BuilderProperty("steps", Order = 5)]
    public double? Steps { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 6)]
    public double? Weight { get; set; }

    /// <summary>Validation rules evaluated against the slider value (<c>@checks</c>).</summary>
    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 7)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>Deserializes and validates a <see cref="Slider"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Slider"/> instance.</returns>
    public static Slider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Slider>(json, options);
}
