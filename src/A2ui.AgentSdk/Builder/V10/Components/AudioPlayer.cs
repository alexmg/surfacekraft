using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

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

    public override string Component => "AudioPlayer";

    [BuilderProperty("url", Required = true, Order = 1)]
    public DynamicString Url { get; set; }

    [BuilderProperty("description", Order = 2)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    public static AudioPlayer FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AudioPlayer>(json, options);
}
