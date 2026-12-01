using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class TextField : ComponentBuilderNode
{
    protected TextField()
    {
        Label = null!;
        Value = null!;
    }

    public TextField(
        DynamicString label,
        DynamicString value,
        DynamicString? placeholder = null,
        OpenEnum<TextFieldVariant>? variant = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Label = label;
        Value = value;
        Placeholder = placeholder;
        Variant = variant ?? TextFieldVariant.ShortText;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "TextField";

    [BuilderProperty("label", Required = true, Order = 1)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Required = true, Order = 2)]
    public DynamicString Value { get; set; }

    [BuilderProperty("placeholder", Order = 3)]
    public DynamicString? Placeholder { get; set; }

    [BuilderProperty("variant", Order = 4)]
    public OpenEnum<TextFieldVariant>? Variant { get; set; } = TextFieldVariant.ShortText;

    [BuilderProperty("weight", Order = 5)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 6)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    public static TextField FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TextField>(json, options);
}
