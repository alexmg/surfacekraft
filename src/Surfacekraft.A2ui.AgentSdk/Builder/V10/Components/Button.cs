using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 interactive button component wrapping a single child component and triggering an <see cref="A2uiAction"/>.</summary>
public class Button : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Button"/> instance for deserialization or subclassing.</summary>
    protected Button()
    {
        Child = null!;
        Action = null!;
    }

    /// <summary>Initializes a new <see cref="Button"/> component.</summary>
    /// <param name="child">The single child component rendered inside the button (typically a <see cref="Text"/> or <see cref="Icon"/>).</param>
    /// <param name="action">The action dispatched or executed when the button is activated.</param>
    /// <param name="variant">Optional visual style hint (defaults to <see cref="ButtonVariant.Default"/>).</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="checks">Optional validation check rules (<c>@checks</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Button(
        Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode child,
        A2uiAction action,
        OpenEnum<ButtonVariant>? variant = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(action);
        Id = id;
        Child = child;
        Action = action;
        Variant = variant ?? ButtonVariant.Default;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Button";

    /// <summary>The single child component rendered inside the button.</summary>
    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode Child { get; set; }

    /// <summary>Visual style hint for the button (defaults to <see cref="ButtonVariant.Default"/>).</summary>
    [BuilderProperty("variant", Order = 2)]
    public OpenEnum<ButtonVariant>? Variant { get; set; } = ButtonVariant.Default;

    /// <summary>The interaction handler invoked when the button is clicked or activated.</summary>
    [BuilderProperty("action", Required = true, Order = 3)]
    public A2uiAction Action { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

    /// <summary>Optional validation check rules applied to this button (<c>@checks</c>).</summary>
    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 5)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>Deserializes and validates a <see cref="Button"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Button"/> instance.</returns>
    public static Button FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Button>(json, options);
}
