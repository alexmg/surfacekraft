using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 container component that renders a single child component inside a card surface.</summary>
public class Card : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Card"/> instance for deserialization or subclassing.</summary>
    protected Card()
    {
        Child = null!;
    }

    /// <summary>Initializes a new <see cref="Card"/> component.</summary>
    /// <param name="child">The single child component rendered inside the card (wrap multiple elements in a <see cref="Row"/> or <see cref="Column"/>).</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Card(
        Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode child,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        Id = id;
        Child = child;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Card";

    /// <summary>The single child component rendered inside the card.</summary>
    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode Child { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates a <see cref="Card"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Card"/> instance.</returns>
    public static Card FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Card>(json, options);
}
