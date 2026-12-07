using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 component that displays a standard catalog icon or custom SVG path.</summary>
public class Icon : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="Icon"/> class for deserialization.</summary>
    protected Icon()
    {
        Name = null!;
    }

    /// <summary>Initializes a new <see cref="Icon"/> component.</summary>
    /// <param name="name">The icon name, custom SVG path, or data binding identifying the icon to display.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    public Icon(
        IconNameValue name,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Id = id;
        Name = name;
        Weight = weight;
        Accessibility = accessibility;
    }

    /// <inheritdoc />
    public override string Component => "Icon";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The icon name, custom SVG path descriptor, or data binding identifying the icon to display.</summary>
    [BuilderProperty("name", Required = true, Order = 2)]
    public IconNameValue Name { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates an <see cref="Icon"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Icon"/> instance.</returns>
    public static Icon FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Icon>(json, options);
}
