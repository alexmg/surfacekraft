using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class Slider : ComponentBuilderNode
{
    protected Slider()
    {
        Value = null!;
    }

    public Slider(
        double max,
        DynamicNumber value,
        double? min = 0,
        double? steps = null,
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
        Max = max;
        Value = value;
        Min = min;
        Steps = steps;
        Label = label;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Slider";

    [BuilderProperty("label", Order = 1)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("min", Order = 2)]
    public double? Min { get; set; } = 0;

    [BuilderProperty("max", Required = true, Order = 3)]
    public double Max { get; set; }

    [BuilderProperty("value", Required = true, Order = 4)]
    public DynamicNumber Value { get; set; }

    [BuilderProperty("steps", Order = 5)]
    public double? Steps { get; set; }

    [BuilderProperty("weight", Order = 6)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 7)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    public static Slider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Slider>(json, options);
}
