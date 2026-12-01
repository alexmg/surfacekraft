using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class Icon : ComponentBuilderNode
{
    protected Icon()
    {
        Name = null!;
    }

    public Icon(
        IconNameValue name,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Id = id;
        Name = name;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Icon";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("name", Required = true, Order = 2)]
    public IconNameValue Name { get; set; }

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Icon FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Icon>(json, options);
}
