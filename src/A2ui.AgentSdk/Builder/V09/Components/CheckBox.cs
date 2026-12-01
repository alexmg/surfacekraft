using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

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
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Label = label;
        Value = value;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    public override string Component => "CheckBox";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("label", Required = true, Order = 4)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Required = true, Order = 5)]
    public DynamicBoolean Value { get; set; }

    public static CheckBox FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckBox>(json, options);
}
