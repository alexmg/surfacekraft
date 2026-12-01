using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Direction = direction ?? ListDirection.Vertical;
        Align = align ?? ListAlign.Stretch;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "List";

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 1)]
    public ChildList Children { get; set; }

    [BuilderProperty("direction", Order = 2)]
    public OpenEnum<ListDirection>? Direction { get; set; } = ListDirection.Vertical;

    [BuilderProperty("align", Order = 3)]
    public OpenEnum<ListAlign>? Align { get; set; } = ListAlign.Stretch;

    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

    public static List FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<List>(json, options);
}
