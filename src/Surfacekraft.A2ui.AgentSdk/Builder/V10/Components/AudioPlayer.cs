using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 media component that plays audio from a URL with an optional description.</summary>
public class AudioPlayer : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="AudioPlayer"/> instance for deserialization or subclassing.</summary>
    protected AudioPlayer()
    {
        Url = null!;
    }

    /// <summary>Initializes a new <see cref="AudioPlayer"/> component.</summary>
    /// <param name="url">The URL of the audio to play.</param>
    /// <param name="description">Optional description of the audio, such as a title or summary.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public AudioPlayer(
        DynamicString url,
        DynamicString? description = null,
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
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "AudioPlayer";

    /// <summary>The URL of the audio to be played.</summary>
    [BuilderProperty("url", Required = true, Order = 1)]
    public DynamicString Url { get; set; }

    /// <summary>Optional description of the audio, such as a title or summary.</summary>
    [BuilderProperty("description", Order = 2)]
    public DynamicString? Description { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates an <see cref="AudioPlayer"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="AudioPlayer"/> instance.</returns>
    public static AudioPlayer FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AudioPlayer>(json, options);
}
