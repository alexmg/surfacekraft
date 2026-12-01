using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class Text : ComponentBuilderNode
{
    protected Text()
    {
        TextValue = null!;
    }

    public Text(
        DynamicString text,
        OpenEnum<TextVariant>? variant = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Id = id;
        TextValue = text;
        Variant = variant ?? TextVariant.Body;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Text";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("text", Required = true, Order = 2)]
    public DynamicString TextValue { get; set; }

    [BuilderProperty("variant", Order = 3)]
    public OpenEnum<TextVariant>? Variant { get; set; } = TextVariant.Body;

    [BuilderProperty("accessibility", Order = 4)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Text FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Text>(json, options);
}
