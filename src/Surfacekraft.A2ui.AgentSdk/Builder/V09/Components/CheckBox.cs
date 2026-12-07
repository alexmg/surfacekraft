using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 checkbox input component with a label and boolean state.</summary>
public class CheckBox : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="CheckBox"/> class for deserialization.</summary>
    protected CheckBox()
    {
        Label = null!;
        Value = null!;
    }

    /// <summary>Initializes a new <see cref="CheckBox"/> component.</summary>
    /// <param name="label">The text displayed next to the checkbox.</param>
    /// <param name="value">The current checked state (<see langword="true"/> for checked, <see langword="false"/> for unchecked).</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    /// <param name="checks">Optional client-side validation rules applied to this input.</param>
    public CheckBox(
        DynamicString label,
        DynamicBoolean value,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Label = label;
        Value = value;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    /// <inheritdoc />
    public override string Component => "CheckBox";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Optional client-side validation rules applied to this checkbox.</summary>
    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>The text displayed next to the checkbox.</summary>
    [BuilderProperty("label", Required = true, Order = 4)]
    public DynamicString Label { get; set; }

    /// <summary>The current checked state of the checkbox.</summary>
    [BuilderProperty("value", Required = true, Order = 5)]
    public DynamicBoolean Value { get; set; }

    /// <summary>Deserializes and validates a <see cref="CheckBox"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CheckBox"/> instance.</returns>
    public static CheckBox FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckBox>(json, options);
}
