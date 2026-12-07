using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 tabbed container component that switches between child views via tab headers.</summary>
public class Tabs : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Tabs"/> instance for deserialization or subclassing.</summary>
    protected Tabs()
    {
        Items = [];
    }

    /// <summary>Initializes a new <see cref="Tabs"/> component.</summary>
    /// <param name="tabs">The ordered collection of <see cref="TabItem"/> definitions.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Tabs(
        IEnumerable<TabItem> tabs,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        Id = id;
        Items = tabs.ToList();
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Tabs";

    /// <summary>The tabs and their associated child components (serialized as <c>tabs</c>).</summary>
    [BuilderProperty("tabs", Required = true, Order = 1)]
    public IReadOnlyList<TabItem> Items { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates a <see cref="Tabs"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Tabs"/> instance.</returns>
    public static Tabs FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Tabs>(json, options);
}
