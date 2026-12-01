using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class Video : ComponentBuilderNode
{
    protected Video()
    {
        Url = null!;
    }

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

    public override string Component => "Video";

    [BuilderProperty("url", Required = true, Order = 1)]
    public DynamicString Url { get; set; }

    [BuilderProperty("posterUrl", ValidationAliases = ["poster_url"], Order = 2)]
    public DynamicString? PosterUrl { get; set; }

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    public static Video FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Video>(json, options);
}
