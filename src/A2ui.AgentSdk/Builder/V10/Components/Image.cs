using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class Image : ComponentBuilderNode
{
    protected Image()
    {
        Url = null!;
    }

    public Image(
        DynamicString url,
        DynamicString? description = null,
        OpenEnum<ImageFit>? fit = null,
        OpenEnum<ImageVariant>? variant = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        Description = description;
        Fit = fit ?? ImageFit.Fill;
        Variant = variant ?? ImageVariant.MediumFeature;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Image";

    [BuilderProperty("url", Required = true, Order = 1)]
    public DynamicString Url { get; set; }

    [BuilderProperty("description", Order = 2)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("fit", Order = 3)]
    public OpenEnum<ImageFit>? Fit { get; set; } = ImageFit.Fill;

    [BuilderProperty("variant", Order = 4)]
    public OpenEnum<ImageVariant>? Variant { get; set; } = ImageVariant.MediumFeature;

    [BuilderProperty("weight", Order = 5)]
    public double? Weight { get; set; }

    public static Image FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Image>(json, options);
}
