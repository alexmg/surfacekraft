using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 container component that renders a single child inside a card surface.</summary>
public class Card : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="Card"/> class for deserialization.</summary>
    protected Card()
    {
        Child = null!;
    }

    /// <summary>Initializes a new <see cref="Card"/> component.</summary>
    /// <param name="child">The single child component rendered inside the card (wrap multiple elements in a <see cref="Column"/> or <see cref="Row"/>).</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    public Card(
        ComponentBuilderNode child,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        Id = id;
        Child = child;
        Weight = weight;
        Accessibility = accessibility;
    }

    /// <inheritdoc />
    public override string Component => "Card";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The single child component rendered inside the card.</summary>
    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 2)]
    public ComponentBuilderNode Child { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates a <see cref="Card"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Card"/> instance.</returns>
    public static Card FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Card>(json, options);
}
