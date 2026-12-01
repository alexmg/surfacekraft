using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class Modal : ComponentBuilderNode
{
    protected Modal()
    {
        Trigger = null!;
        Content = null!;
    }

    public Modal(
        A2ui.AgentSdk.Builder.ComponentBuilderNode trigger,
        A2ui.AgentSdk.Builder.ComponentBuilderNode content,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(content);
        Id = id;
        Trigger = trigger;
        Content = content;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Modal";

    [ChildSlot]
    [BuilderProperty("trigger", Required = true, Order = 1)]
    public A2ui.AgentSdk.Builder.ComponentBuilderNode Trigger { get; set; }

    [ChildSlot]
    [BuilderProperty("content", Required = true, Order = 2)]
    public A2ui.AgentSdk.Builder.ComponentBuilderNode Content { get; set; }

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    public static Modal FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Modal>(json, options);
}
