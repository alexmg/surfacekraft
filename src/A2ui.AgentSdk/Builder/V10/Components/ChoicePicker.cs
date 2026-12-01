using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null,
        IDictionary<string, JsonNode?>? extensions = null)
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
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "ChoicePicker";

    [BuilderProperty("label", Order = 1)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("variant", Order = 2)]
    public OpenEnum<ChoicePickerVariant>? Variant { get; set; } = ChoicePickerVariant.MutuallyExclusive;

    [BuilderProperty("options", Required = true, Order = 3)]
    public IReadOnlyList<ChoicePickerOption> Options { get; set; }

    [BuilderProperty("value", Required = true, Order = 4)]
    public DynamicStringList Value { get; set; }

    [BuilderProperty("displayStyle", ValidationAliases = ["display_style"], Order = 5)]
    public OpenEnum<ChoicePickerDisplayStyle>? DisplayStyle { get; set; } = ChoicePickerDisplayStyle.Checkbox;

    [BuilderProperty("filterable", Order = 6)]
    public bool? Filterable { get; set; } = false;

    [BuilderProperty("weight", Order = 7)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 8)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    public static ChoicePicker FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ChoicePicker>(json, options);
}
