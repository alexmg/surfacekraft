using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 video player component with an optional poster image URL.</summary>
public class Video : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Video"/> instance for deserialization or subclassing.</summary>
    protected Video()
    {
        Url = null!;
    }

    /// <summary>Initializes a new <see cref="Video"/> component.</summary>
    /// <param name="url">The URL of the video stream or file to play.</param>
    /// <param name="posterUrl">Optional URL of a poster image shown before playback starts.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Video(
        DynamicString url,
        DynamicString? posterUrl = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        PosterUrl = posterUrl;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Video";

    /// <summary>The URL of the video to be played.</summary>
    [BuilderProperty("url", Required = true, Order = 1)]
    public DynamicString Url { get; set; }

    /// <summary>Optional URL of a poster image displayed while the video loads or before playback.</summary>
    [BuilderProperty("posterUrl", ValidationAliases = ["poster_url"], Order = 2)]
    public DynamicString? PosterUrl { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates a <see cref="Video"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Video"/> instance.</returns>
    public static Video FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Video>(json, options);
}
