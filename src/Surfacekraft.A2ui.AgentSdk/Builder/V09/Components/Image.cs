using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 component that displays an image from a URL.</summary>
public class Image : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="Image"/> class for deserialization.</summary>
    protected Image()
    {
        Url = null!;
    }

    /// <summary>Initializes a new <see cref="Image"/> component.</summary>
    /// <param name="url">The URL of the image to display.</param>
    /// <param name="description">Optional accessibility text describing the image.</param>
    /// <param name="fit">Optional resize mode matching CSS <c>object-fit</c>; defaults to <see cref="ImageFit.Fill"/>.</param>
    /// <param name="variant">Optional size and style hint; defaults to <see cref="ImageVariant.MediumFeature"/>.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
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

    /// <inheritdoc />
    public override string Component => "Image";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The URL of the image to display.</summary>
    [BuilderProperty("url", Required = true, Order = 2)]
    public DynamicString Url { get; set; }

    /// <summary>Optional accessibility text for the image.</summary>
    [BuilderProperty("description", Order = 3)]
    public DynamicString? Description { get; set; }

    /// <summary>Specifies how the image should be resized to fit its container; defaults to <see cref="ImageFit.Fill"/>.</summary>
    [BuilderProperty("fit", Order = 4)]
    public OpenEnum<ImageFit>? Fit { get; set; } = ImageFit.Fill;

    /// <summary>A hint for the image size and style; defaults to <see cref="ImageVariant.MediumFeature"/>.</summary>
    [BuilderProperty("variant", Order = 5)]
    public OpenEnum<ImageVariant>? Variant { get; set; } = ImageVariant.MediumFeature;

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 6)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates an <see cref="Image"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Image"/> instance.</returns>
    public static Image FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Image>(json, options);
}
