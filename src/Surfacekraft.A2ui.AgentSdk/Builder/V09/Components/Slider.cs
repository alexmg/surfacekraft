using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 numeric slider input component.</summary>
public class Slider : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="Slider"/> class for deserialization.</summary>
    protected Slider()
    {
        Value = null!;
    }

    /// <summary>Initializes a new <see cref="Slider"/> component.</summary>
    /// <param name="max">The maximum allowed value of the slider.</param>
    /// <param name="value">The current numeric value of the slider.</param>
    /// <param name="min">Optional minimum allowed value of the slider; defaults to <c>0</c>.</param>
    /// <param name="label">Optional label for the slider.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    /// <param name="checks">Optional client-side validation rules applied to this input.</param>
    public Slider(
        double max,
        DynamicNumber value,
        double? min = 0,
        DynamicString? label = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Max = max;
        Value = value;
        Min = min;
        Label = label;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    /// <inheritdoc />
    public override string Component => "Slider";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Optional client-side validation rules applied to this slider.</summary>
    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>Optional label for the slider.</summary>
    [BuilderProperty("label", Order = 4)]
    public DynamicString? Label { get; set; }

    /// <summary>The minimum value of the slider; defaults to <c>0</c>.</summary>
    [BuilderProperty("min", Order = 5)]
    public double? Min { get; set; } = 0;

    /// <summary>The maximum value of the slider.</summary>
    [BuilderProperty("max", Required = true, Order = 6)]
    public double Max { get; set; }

    /// <summary>The current numeric value of the slider.</summary>
    [BuilderProperty("value", Required = true, Order = 7)]
    public DynamicNumber Value { get; set; }

    /// <summary>Deserializes and validates a <see cref="Slider"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Slider"/> instance.</returns>
    public static Slider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Slider>(json, options);
}
