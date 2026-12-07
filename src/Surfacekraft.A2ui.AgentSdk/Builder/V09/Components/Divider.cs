using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 visual separator line component.</summary>
public class Divider : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Divider"/> component.</summary>
    /// <param name="axis">Optional orientation of the divider; defaults to <see cref="DividerAxis.Horizontal"/>.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    public Divider(
        OpenEnum<DividerAxis>? axis = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        Id = id;
        Axis = axis ?? DividerAxis.Horizontal;
        Weight = weight;
        Accessibility = accessibility;
    }

    /// <inheritdoc />
    public override string Component => "Divider";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The orientation of the divider; defaults to <see cref="DividerAxis.Horizontal"/>.</summary>
    [BuilderProperty("axis", Order = 2)]
    public OpenEnum<DividerAxis>? Axis { get; set; } = DividerAxis.Horizontal;

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates a <see cref="Divider"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Divider"/> instance.</returns>
    public static Divider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Divider>(json, options);
}
