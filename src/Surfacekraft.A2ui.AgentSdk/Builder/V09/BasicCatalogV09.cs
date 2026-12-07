using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Registry for A2UI v0.9 Basic Catalog component builder types.</summary>
public static class BasicCatalogV09
{
    /// <summary>The canonical catalog identifier URI for the A2UI v0.9 Basic Catalog.</summary>
    public const string CatalogId = "https://a2ui.org/specification/v0_9/catalogs/basic/catalog.json";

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

    /// <summary>Looks up the builder <see cref="Type"/> for a v0.9 Basic Catalog component name.</summary>
    /// <param name="componentName">The catalog component discriminator name (e.g., <c>"Text"</c>, <c>"Button"</c>).</param>
    /// <returns>The matching <see cref="ComponentBuilderNode"/> subtype, or <see langword="null"/> if the name is not registered.</returns>
    public static Type? TryGetComponentType(string componentName) =>
        ComponentTypes.TryGetValue(componentName, out var type) ? type : null;

    /// <summary>Deserializes a wire-format JSON component object into a strongly typed v0.9 <see cref="ComponentBuilderNode"/>.</summary>
    /// <param name="json">The wire-format JSON object containing a <c>component</c> discriminator property.</param>
    /// <param name="options">Validation options controlling unknown fields and open enums; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="ComponentBuilderNode"/> instance.</returns>
    public static ComponentBuilderNode FromJson(JsonObject json, BuilderValidationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        return BuilderSerializer.DeserializeComponentNode(
            json,
            typeof(ComponentBuilderNode),
            options ?? BuilderValidationOptions.Strict,
            typeof(BasicCatalogV09),
            "component");
    }
}
