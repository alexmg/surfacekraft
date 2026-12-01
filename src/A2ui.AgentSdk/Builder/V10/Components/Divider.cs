using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class Divider : ComponentBuilderNode
{
    public Divider(
        OpenEnum<DividerAxis>? axis = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        Id = id;
        Axis = axis ?? DividerAxis.Horizontal;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Divider";

    [BuilderProperty("axis", Order = 1)]
    public OpenEnum<DividerAxis>? Axis { get; set; } = DividerAxis.Horizontal;

    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

    public static Divider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Divider>(json, options);
}
