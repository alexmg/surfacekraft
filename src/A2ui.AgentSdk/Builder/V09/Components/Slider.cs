using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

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
        DynamicString? label = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Max = max;
        Value = value;
        Min = min;
        Label = label;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    public override string Component => "Slider";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("label", Order = 4)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("min", Order = 5)]
    public double? Min { get; set; } = 0;

    [BuilderProperty("max", Required = true, Order = 6)]
    public double Max { get; set; }

    [BuilderProperty("value", Required = true, Order = 7)]
    public DynamicNumber Value { get; set; }

    public static Slider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Slider>(json, options);
}
