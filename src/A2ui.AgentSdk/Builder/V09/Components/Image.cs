using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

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
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        Description = description;
        Fit = fit ?? ImageFit.Fill;
        Variant = variant ?? ImageVariant.MediumFeature;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Image";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("url", Required = true, Order = 2)]
    public DynamicString Url { get; set; }

    [BuilderProperty("description", Order = 3)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("fit", Order = 4)]
    public OpenEnum<ImageFit>? Fit { get; set; } = ImageFit.Fill;

    [BuilderProperty("variant", Order = 5)]
    public OpenEnum<ImageVariant>? Variant { get; set; } = ImageVariant.MediumFeature;

    [BuilderProperty("accessibility", Order = 6)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Image FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Image>(json, options);
}
