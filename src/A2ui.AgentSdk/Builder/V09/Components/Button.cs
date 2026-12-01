using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class Button : ComponentBuilderNode
{
    protected Button()
    {
        Child = null!;
        Action = null!;
    }

    public Button(
        ComponentBuilderNode child,
        A2uiAction action,
        OpenEnum<ButtonVariant>? variant = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(action);
        Id = id;
        Child = child;
        Action = action;
        Variant = variant ?? ButtonVariant.Default;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    public override string Component => "Button";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 4)]
    public ComponentBuilderNode Child { get; set; }

    [BuilderProperty("variant", Order = 5)]
    public OpenEnum<ButtonVariant>? Variant { get; set; } = ButtonVariant.Default;

    [BuilderProperty("action", Required = true, Order = 6)]
    public A2uiAction Action { get; set; }

    public static Button FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Button>(json, options);
}
