using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class Video : ComponentBuilderNode
{
    protected Video()
    {
        Url = null!;
    }

    public Video(
        DynamicString url,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Video";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("url", Required = true, Order = 2)]
    public DynamicString Url { get; set; }

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Video FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Video>(json, options);
}
