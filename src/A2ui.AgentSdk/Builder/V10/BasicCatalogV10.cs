using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Registry for A2UI v1.0 Basic Catalog component builder types.</summary>
public static class BasicCatalogV10
{
    public const string CatalogId = "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json";

    private static readonly Dictionary<string, Type> ComponentTypes = new(StringComparer.Ordinal)
    {
        ["Text"] = typeof(Text),
        ["Image"] = typeof(Image),
        ["Icon"] = typeof(Icon),
        ["Video"] = typeof(Video),
        ["AudioPlayer"] = typeof(AudioPlayer),
        ["Row"] = typeof(Row),
        ["Column"] = typeof(Column),
        ["List"] = typeof(List),
        ["Card"] = typeof(Card),
        ["Tabs"] = typeof(Tabs),
        ["Modal"] = typeof(Modal),
        ["Divider"] = typeof(Divider),
        ["Button"] = typeof(Button),
        ["TextField"] = typeof(TextField),
        ["CheckBox"] = typeof(CheckBox),
        ["ChoicePicker"] = typeof(ChoicePicker),
        ["Slider"] = typeof(Slider),
        ["DateTimeInput"] = typeof(DateTimeInput),
    };

    public static Type? TryGetComponentType(string componentName) =>
        ComponentTypes.TryGetValue(componentName, out var type) ? type : null;

    public static A2ui.AgentSdk.Builder.ComponentBuilderNode FromJson(
        JsonObject json,
        BuilderValidationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        return BuilderSerializer.DeserializeComponentNode(
            json,
            typeof(ComponentBuilderNode),
            options ?? BuilderValidationOptions.Strict,
            typeof(BasicCatalogV10),
            "component");
    }
}
