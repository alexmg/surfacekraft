using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Registry for A2UI v1.0 Basic Catalog component builder types.</summary>
public static class BasicCatalogV10
{
    /// <summary>Canonical catalog identifier URI for the A2UI v1.0 Basic Catalog.</summary>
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

    /// <summary>Looks up the CLR builder type for a v1.0 Basic Catalog component name.</summary>
    /// <param name="componentName">The A2UI component discriminator name (for example, <c>"Text"</c> or <c>"Button"</c>).</param>
    /// <returns>The matching <see cref="ComponentBuilderNode"/> type, or <see langword="null"/> if not registered.</returns>
    public static Type? TryGetComponentType(string componentName) =>
        ComponentTypes.TryGetValue(componentName, out var type) ? type : null;

    /// <summary>Deserializes and validates a v1.0 Basic Catalog component JSON object into a typed builder node.</summary>
    /// <param name="json">The wire-format component <see cref="JsonObject"/>.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode"/> instance.</returns>
    public static Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode FromJson(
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
