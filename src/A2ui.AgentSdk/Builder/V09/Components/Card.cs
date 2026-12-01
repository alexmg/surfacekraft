using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class Card : ComponentBuilderNode
{
    protected Card()
    {
        Child = null!;
    }

    public Card(
        ComponentBuilderNode child,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        Id = id;
        Child = child;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Card";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 2)]
    public ComponentBuilderNode Child { get; set; }

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Card FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Card>(json, options);
}
