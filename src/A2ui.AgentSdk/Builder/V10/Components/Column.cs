using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Justify = justify ?? FlexJustify.Start;
        Align = align ?? FlexAlign.Stretch;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Column";

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 1)]
    public ChildList Children { get; set; }

    [BuilderProperty("justify", Order = 2)]
    public OpenEnum<FlexJustify>? Justify { get; set; } = FlexJustify.Start;

    [BuilderProperty("align", Order = 3)]
    public OpenEnum<FlexAlign>? Align { get; set; } = FlexAlign.Stretch;

    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

    public static Column FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Column>(json, options);
}
