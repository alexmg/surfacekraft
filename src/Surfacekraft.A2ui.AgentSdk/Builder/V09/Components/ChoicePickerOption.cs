using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An option entry for <see cref="ChoicePicker"/>.</summary>
public sealed class ChoicePickerOption : BuilderBaseModel
{
    internal ChoicePickerOption()
    {
        Label = null!;
        Value = string.Empty;
    }

    /// <summary>Initializes a new <see cref="ChoicePickerOption"/>.</summary>
    /// <param name="label">The display text for this option.</param>
    /// <param name="value">The stable value associated with this option.</param>
    public ChoicePickerOption(DynamicString label, string value)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        Label = label;
        Value = value;
    }

    /// <summary>The text displayed for this option.</summary>
    [BuilderProperty("label", Required = true, Order = 0)]
    public DynamicString Label { get; set; }

    /// <summary>The stable value associated with this option.</summary>
    [BuilderProperty("value", Required = true, Order = 1)]
    public string Value { get; set; }

    /// <summary>Deserializes and validates a <see cref="ChoicePickerOption"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="ChoicePickerOption"/> instance.</returns>
    public static ChoicePickerOption FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ChoicePickerOption>(json, options);
}
