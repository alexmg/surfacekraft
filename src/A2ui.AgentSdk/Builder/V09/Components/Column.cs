using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

public class Column : ComponentBuilderNode
{
    protected Column()
    {
        Children = null!;
    }

    public Column(
        ChildList children,
        OpenEnum<FlexJustify>? justify = null,
        OpenEnum<FlexAlign>? align = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Justify = justify ?? FlexJustify.Start;
        Align = align ?? FlexAlign.Stretch;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Column";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 2)]
    public ChildList Children { get; set; }

    [BuilderProperty("justify", Order = 3)]
    public OpenEnum<FlexJustify>? Justify { get; set; } = FlexJustify.Start;

    [BuilderProperty("align", Order = 4)]
    public OpenEnum<FlexAlign>? Align { get; set; } = FlexAlign.Stretch;

    [BuilderProperty("accessibility", Order = 5)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Column FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Column>(json, options);
}
