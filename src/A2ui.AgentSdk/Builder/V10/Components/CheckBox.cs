using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class CheckBox : ComponentBuilderNode
{
    protected CheckBox()
    {
        Label = null!;
        Value = null!;
    }

    public CheckBox(
        DynamicString label,
        DynamicBoolean value,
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
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "CheckBox";

    [BuilderProperty("label", Required = true, Order = 1)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Required = true, Order = 2)]
    public DynamicBoolean Value { get; set; }

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 4)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    public static CheckBox FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckBox>(json, options);
}
