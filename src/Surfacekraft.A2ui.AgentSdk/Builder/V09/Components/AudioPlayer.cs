using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 component that plays an audio resource from a URL.</summary>
public class AudioPlayer : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="AudioPlayer"/> class for deserialization.</summary>
    protected AudioPlayer()
    {
        Url = null!;
    }

    /// <summary>Initializes a new <see cref="AudioPlayer"/> component.</summary>
    /// <param name="url">The URL of the audio to be played.</param>
    /// <param name="description">Optional description of the audio, such as a title or summary.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    public AudioPlayer(
        DynamicString url,
        DynamicString? description = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        Description = description;
        Weight = weight;
        Accessibility = accessibility;
    }

    /// <inheritdoc />
    public override string Component => "AudioPlayer";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The URL of the audio to be played.</summary>
    [BuilderProperty("url", Required = true, Order = 2)]
    public DynamicString Url { get; set; }

    /// <summary>An optional description of the audio, such as a title or summary.</summary>
    [BuilderProperty("description", Order = 3)]
    public DynamicString? Description { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 4)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates an <see cref="AudioPlayer"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="AudioPlayer"/> instance.</returns>
    public static AudioPlayer FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AudioPlayer>(json, options);
}
