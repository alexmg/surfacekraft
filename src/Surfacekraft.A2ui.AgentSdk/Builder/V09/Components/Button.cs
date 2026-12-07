using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An interactive A2UI v0.9 button component that triggers an <see cref="A2uiAction"/> when pressed.</summary>
public class Button : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="Button"/> class for deserialization.</summary>
    protected Button()
    {
        Child = null!;
        Action = null!;
    }

    /// <summary>Initializes a new <see cref="Button"/> component.</summary>
    /// <param name="child">The child component rendered inside the button (typically a <see cref="Text"/> or <see cref="Icon"/>).</param>
    /// <param name="action">The interaction handler invoked when the button is activated.</param>
    /// <param name="variant">Optional visual style hint; defaults to <see cref="ButtonVariant.Default"/>.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    /// <param name="checks">Optional client-side validation checks evaluated for the button.</param>
    public Button(
        ComponentBuilderNode child,
        A2uiAction action,
        OpenEnum<ButtonVariant>? variant = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(action);
        Id = id;
        Child = child;
        Action = action;
        Variant = variant ?? ButtonVariant.Default;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    /// <inheritdoc />
    public override string Component => "Button";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Optional client-side validation rules associated with this button.</summary>
    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>The single child component rendered inside the button.</summary>
    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 4)]
    public ComponentBuilderNode Child { get; set; }

    /// <summary>A hint for the button's visual style; defaults to <see cref="ButtonVariant.Default"/>.</summary>
    [BuilderProperty("variant", Order = 5)]
    public OpenEnum<ButtonVariant>? Variant { get; set; } = ButtonVariant.Default;

    /// <summary>The interaction handler invoked when the button is pressed.</summary>
    [BuilderProperty("action", Required = true, Order = 6)]
    public A2uiAction Action { get; set; }

    /// <summary>Deserializes and validates a <see cref="Button"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Button"/> instance.</returns>
    public static Button FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Button>(json, options);
}
