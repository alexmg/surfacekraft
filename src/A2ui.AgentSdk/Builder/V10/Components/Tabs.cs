using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        Id = id;
        Items = tabs.ToList();
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Tabs";

    [BuilderProperty("tabs", Required = true, Order = 1)]
    public IReadOnlyList<TabItem> Items { get; set; }

    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

    public static Tabs FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Tabs>(json, options);
}
