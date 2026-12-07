using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 component displaying an image from a URL with optional fit and size variant.</summary>
public class Image : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Image"/> instance for deserialization or subclassing.</summary>
    protected Image()
    {
        Url = null!;
    }

    /// <summary>Initializes a new <see cref="Image"/> component.</summary>
    /// <param name="url">The URL of the image to display.</param>
    /// <param name="description">Optional descriptive alt text for accessibility and fallback display.</param>
    /// <param name="fit">Optional image scaling and cropping behavior; defaults to <see cref="ImageFit.Fill"/>.</param>
    /// <param name="variant">Optional visual presentation variant; defaults to <see cref="ImageVariant.MediumFeature"/>.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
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

    /// <inheritdoc />
    public override string Component => "Image";

    /// <summary>The URL of the image to display.</summary>
    [BuilderProperty("url", Required = true, Order = 1)]
    public DynamicString Url { get; set; }

    /// <summary>Descriptive alt text for the image.</summary>
    [BuilderProperty("description", Order = 2)]
    public DynamicString? Description { get; set; }

    /// <summary>How the image should be resized to fit its container; defaults to <see cref="ImageFit.Fill"/>.</summary>
    [BuilderProperty("fit", Order = 3)]
    public OpenEnum<ImageFit>? Fit { get; set; } = ImageFit.Fill;

    /// <summary>A hint for the image size and style; defaults to <see cref="ImageVariant.MediumFeature"/>.</summary>
    [BuilderProperty("variant", Order = 4)]
    public OpenEnum<ImageVariant>? Variant { get; set; } = ImageVariant.MediumFeature;

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 5)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates an <see cref="Image"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Image"/> instance.</returns>
    public static Image FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Image>(json, options);
}
