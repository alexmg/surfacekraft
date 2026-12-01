using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>An option entry for <see cref="ChoicePicker"/> (v1.0).</summary>
public sealed class ChoicePickerOption : BuilderBaseModel
{
    internal ChoicePickerOption()
    {
        Label = null!;
        Value = string.Empty;
    }

    public ChoicePickerOption(DynamicString label, string value)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        Label = label;
        Value = value;
    }

    [BuilderProperty("label", Required = true, Order = 0)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Required = true, Order = 1)]
    public string Value { get; set; }

    public static ChoicePickerOption FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ChoicePickerOption>(json, options);
}
