using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class DateTimeInput : ComponentBuilderNode
{
    protected DateTimeInput()
    {
        Value = null!;
    }

    public DateTimeInput(
        DynamicString value,
        bool? enableDate = false,
        bool? enableTime = false,
        DynamicValue? min = null,
        DynamicValue? max = null,
        DynamicString? label = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Value = value;
        EnableDate = enableDate;
        EnableTime = enableTime;
        Min = min;
        Max = max;
        Label = label;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "DateTimeInput";

    [BuilderProperty("value", Required = true, Order = 1)]
    public DynamicString Value { get; set; }

    [BuilderProperty("enableDate", ValidationAliases = ["enable_date"], Order = 2)]
    public bool? EnableDate { get; set; } = false;

    [BuilderProperty("enableTime", ValidationAliases = ["enable_time"], Order = 3)]
    public bool? EnableTime { get; set; } = false;

    [BuilderProperty("min", Order = 4)]
    public DynamicValue? Min { get; set; }

    [BuilderProperty("max", Order = 5)]
    public DynamicValue? Max { get; set; }

    [BuilderProperty("label", Order = 6)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("weight", Order = 7)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 8)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    public static DateTimeInput FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DateTimeInput>(json, options);
}
