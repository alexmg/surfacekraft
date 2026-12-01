using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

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
        DynamicString? min = null,
        DynamicString? max = null,
        DynamicString? label = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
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
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    public override string Component => "DateTimeInput";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("value", Required = true, Order = 4)]
    public DynamicString Value { get; set; }

    [BuilderProperty("enableDate", ValidationAliases = ["enable_date"], Order = 5)]
    public bool? EnableDate { get; set; } = false;

    [BuilderProperty("enableTime", ValidationAliases = ["enable_time"], Order = 6)]
    public bool? EnableTime { get; set; } = false;

    [BuilderProperty("min", Order = 7)]
    public DynamicString? Min { get; set; }

    [BuilderProperty("max", Order = 8)]
    public DynamicString? Max { get; set; }

    [BuilderProperty("label", Order = 9)]
    public DynamicString? Label { get; set; }

    public static DateTimeInput FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DateTimeInput>(json, options);
}
