using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class Divider : ComponentBuilderNode
{
    public Divider(
        OpenEnum<DividerAxis>? axis = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        Id = id;
        Axis = axis ?? DividerAxis.Horizontal;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Divider";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("axis", Order = 2)]
    public OpenEnum<DividerAxis>? Axis { get; set; } = DividerAxis.Horizontal;

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Divider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Divider>(json, options);
}
