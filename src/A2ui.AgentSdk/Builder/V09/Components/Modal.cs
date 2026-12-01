using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class Modal : ComponentBuilderNode
{
    protected Modal()
    {
        Trigger = null!;
        Content = null!;
    }

    public Modal(
        ComponentBuilderNode trigger,
        ComponentBuilderNode content,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(content);
        Id = id;
        Trigger = trigger;
        Content = content;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Modal";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [ChildSlot]
    [BuilderProperty("trigger", Required = true, Order = 2)]
    public ComponentBuilderNode Trigger { get; set; }

    [ChildSlot]
    [BuilderProperty("content", Required = true, Order = 3)]
    public ComponentBuilderNode Content { get; set; }

    [BuilderProperty("accessibility", Order = 4)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Modal FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Modal>(json, options);
}
