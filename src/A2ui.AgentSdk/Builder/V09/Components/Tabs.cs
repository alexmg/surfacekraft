using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class Tabs : ComponentBuilderNode
{
    protected Tabs()
    {
        Items = [];
    }

    public Tabs(
        IEnumerable<TabItem> tabs,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        Id = id;
        Items = tabs.ToList();
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Tabs";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("tabs", Required = true, Order = 2)]
    public IReadOnlyList<TabItem> Items { get; set; }

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Tabs FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Tabs>(json, options);
}
