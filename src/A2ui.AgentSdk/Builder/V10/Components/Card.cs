using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class Card : ComponentBuilderNode
{
    protected Card()
    {
        Child = null!;
    }

    public Card(
        A2ui.AgentSdk.Builder.ComponentBuilderNode child,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        Id = id;
        Child = child;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Card";

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public A2ui.AgentSdk.Builder.ComponentBuilderNode Child { get; set; }

    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

    public static Card FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Card>(json, options);
}
