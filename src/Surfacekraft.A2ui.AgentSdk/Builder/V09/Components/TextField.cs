using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 text input field component.</summary>
public class TextField : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="TextField"/> class for deserialization.</summary>
    protected TextField()
    {
        Label = null!;
    }

    /// <summary>Initializes a new <see cref="TextField"/> component.</summary>
    /// <param name="label">The text label for the input field.</param>
    /// <param name="value">Optional current value of the text field.</param>
    /// <param name="variant">Optional input presentation variant; defaults to <see cref="TextFieldVariant.ShortText"/>.</param>
    /// <param name="validationRegexp">Optional regular expression used for client-side input validation.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    /// <param name="checks">Optional client-side validation rules applied to this input.</param>
    public TextField(
        DynamicString label,
        DynamicString? value = null,
        OpenEnum<TextFieldVariant>? variant = null,
        string? validationRegexp = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        Id = id;
        Label = label;
        Value = value;
        Variant = variant ?? TextFieldVariant.ShortText;
        ValidationRegexp = validationRegexp;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    /// <inheritdoc />
    public override string Component => "TextField";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Optional client-side validation rules applied to this text field.</summary>
    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>The text label for the input field.</summary>
    [BuilderProperty("label", Required = true, Order = 4)]
    public DynamicString Label { get; set; }

    /// <summary>The current value of the text field.</summary>
    [BuilderProperty("value", Order = 5)]
    public DynamicString? Value { get; set; }

    /// <summary>The type of input field to display; defaults to <see cref="TextFieldVariant.ShortText"/>.</summary>
    [BuilderProperty("variant", Order = 6)]
    public OpenEnum<TextFieldVariant>? Variant { get; set; } = TextFieldVariant.ShortText;

    /// <summary>Optional regular expression used for client-side validation of the input.</summary>
    [BuilderProperty("validationRegexp", ValidationAliases = ["validation_regexp"], Order = 7)]
    public string? ValidationRegexp { get; set; }

    /// <summary>Deserializes and validates a <see cref="TextField"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="TextField"/> instance.</returns>
    public static TextField FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TextField>(json, options);
}
