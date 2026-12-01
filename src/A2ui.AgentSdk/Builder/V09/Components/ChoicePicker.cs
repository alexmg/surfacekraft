using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class ChoicePicker : ComponentBuilderNode
{
    protected ChoicePicker()
    {
        Options = [];
        Value = null!;
    }

    public ChoicePicker(
        IEnumerable<ChoicePickerOption> options,
        DynamicStringList value,
        DynamicString? label = null,
        OpenEnum<ChoicePickerVariant>? variant = null,
        OpenEnum<ChoicePickerDisplayStyle>? displayStyle = null,
        bool? filterable = false,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Options = options.ToList();
        Value = value;
        Label = label;
        Variant = variant ?? ChoicePickerVariant.MutuallyExclusive;
        DisplayStyle = displayStyle ?? ChoicePickerDisplayStyle.Checkbox;
        Filterable = filterable;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    public override string Component => "ChoicePicker";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("label", Order = 4)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("variant", Order = 5)]
    public OpenEnum<ChoicePickerVariant>? Variant { get; set; } = ChoicePickerVariant.MutuallyExclusive;

    [BuilderProperty("options", Required = true, Order = 6)]
    public IReadOnlyList<ChoicePickerOption> Options { get; set; }

    [BuilderProperty("value", Required = true, Order = 7)]
    public DynamicStringList Value { get; set; }

    [BuilderProperty("displayStyle", ValidationAliases = ["display_style"], Order = 8)]
    public OpenEnum<ChoicePickerDisplayStyle>? DisplayStyle { get; set; } = ChoicePickerDisplayStyle.Checkbox;

    [BuilderProperty("filterable", Order = 9)]
    public bool? Filterable { get; set; } = false;

    public static ChoicePicker FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ChoicePicker>(json, options);
}
