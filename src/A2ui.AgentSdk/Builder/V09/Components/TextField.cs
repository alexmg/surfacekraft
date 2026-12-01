using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class TextField : ComponentBuilderNode
{
    protected TextField()
    {
        Label = null!;
    }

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

    public override string Component => "TextField";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("label", Required = true, Order = 4)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Order = 5)]
    public DynamicString? Value { get; set; }

    [BuilderProperty("variant", Order = 6)]
    public OpenEnum<TextFieldVariant>? Variant { get; set; } = TextFieldVariant.ShortText;

    [BuilderProperty("validationRegexp", ValidationAliases = ["validation_regexp"], Order = 7)]
    public string? ValidationRegexp { get; set; }

    public static TextField FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TextField>(json, options);
}
