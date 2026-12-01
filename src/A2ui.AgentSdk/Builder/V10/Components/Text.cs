using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class Text : ComponentBuilderNode
{
    protected Text()
    {
        TextValue = null!;
    }

    public Text(
        DynamicString text,
        OpenEnum<TextVariant>? variant = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Id = id;
        TextValue = text;
        Variant = variant ?? TextVariant.Body;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Text";

    [BuilderProperty("text", Required = true, Order = 1)]
    public DynamicString TextValue { get; set; }

    [BuilderProperty("variant", Order = 2)]
    public OpenEnum<TextVariant>? Variant { get; set; } = TextVariant.Body;

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    public static Text FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Text>(json, options);
}
