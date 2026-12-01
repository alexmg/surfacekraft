using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class AudioPlayer : ComponentBuilderNode
{
    protected AudioPlayer()
    {
        Url = null!;
    }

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

    public override string Component => "AudioPlayer";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("url", Required = true, Order = 2)]
    public DynamicString Url { get; set; }

    [BuilderProperty("description", Order = 3)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("accessibility", Order = 4)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static AudioPlayer FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AudioPlayer>(json, options);
}
