using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Id = id;
        Name = name;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Icon";

    [BuilderProperty("name", Required = true, Order = 1)]
    public IconNameValue Name { get; set; }

    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

    public static Icon FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Icon>(json, options);
}
