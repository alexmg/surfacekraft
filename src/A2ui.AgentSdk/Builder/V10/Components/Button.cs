using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

public class Button : ComponentBuilderNode
{
    protected Button()
    {
        Child = null!;
        Action = null!;
    }

    public Button(
        A2ui.AgentSdk.Builder.ComponentBuilderNode child,
        A2uiAction action,
        OpenEnum<ButtonVariant>? variant = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(action);
        Id = id;
        Child = child;
        Action = action;
        Variant = variant ?? ButtonVariant.Default;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Button";

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public A2ui.AgentSdk.Builder.ComponentBuilderNode Child { get; set; }

    [BuilderProperty("variant", Order = 2)]
    public OpenEnum<ButtonVariant>? Variant { get; set; } = ButtonVariant.Default;

    [BuilderProperty("action", Required = true, Order = 3)]
    public A2uiAction Action { get; set; }

    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 5)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    public static Button FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Button>(json, options);
}
