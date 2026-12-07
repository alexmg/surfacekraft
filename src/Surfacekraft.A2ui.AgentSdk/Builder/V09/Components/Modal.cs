using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 modal dialog component paired with a trigger component that opens it.</summary>
public class Modal : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="Modal"/> class for deserialization.</summary>
    protected Modal()
    {
        Trigger = null!;
        Content = null!;
    }

    /// <summary>Initializes a new <see cref="Modal"/> component.</summary>
    /// <param name="trigger">The component that opens the modal when interacted with (for example, a <see cref="Button"/>).</param>
    /// <param name="content">The component displayed inside the modal overlay.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    public Modal(
        ComponentBuilderNode trigger,
        ComponentBuilderNode content,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(content);
        Id = id;
        Trigger = trigger;
        Content = content;
        Weight = weight;
        Accessibility = accessibility;
    }

    /// <inheritdoc />
    public override string Component => "Modal";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>The component that opens the modal when interacted with.</summary>
    [ChildSlot]
    [BuilderProperty("trigger", Required = true, Order = 2)]
    public ComponentBuilderNode Trigger { get; set; }

    /// <summary>The component displayed inside the modal.</summary>
    [ChildSlot]
    [BuilderProperty("content", Required = true, Order = 3)]
    public ComponentBuilderNode Content { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 4)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Deserializes and validates a <see cref="Modal"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Modal"/> instance.</returns>
    public static Modal FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Modal>(json, options);
}
