using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class List : ComponentBuilderNode
{
    protected List()
    {
        Children = null!;
    }

    public List(
        ChildList children,
        OpenEnum<ListDirection>? direction = null,
        OpenEnum<ListAlign>? align = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Direction = direction ?? ListDirection.Vertical;
        Align = align ?? ListAlign.Stretch;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "List";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 2)]
    public ChildList Children { get; set; }

    [BuilderProperty("direction", Order = 3)]
    public OpenEnum<ListDirection>? Direction { get; set; } = ListDirection.Vertical;

    [BuilderProperty("align", Order = 4)]
    public OpenEnum<ListAlign>? Align { get; set; } = ListAlign.Stretch;

    [BuilderProperty("accessibility", Order = 5)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static List FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<List>(json, options);
}
