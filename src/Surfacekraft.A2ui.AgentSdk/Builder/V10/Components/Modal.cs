using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 modal dialog component pairing an entry-point trigger component with dialog content.</summary>
public class Modal : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Modal"/> instance for deserialization or subclassing.</summary>
    protected Modal()
    {
        Trigger = null!;
        Content = null!;
    }

    /// <summary>Initializes a new <see cref="Modal"/> component.</summary>
    /// <param name="trigger">The <see cref="Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode"/> that opens the modal when activated.</param>
    /// <param name="content">The <see cref="Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode"/> rendered inside the modal dialog.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Modal(
        Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode trigger,
        Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode content,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(content);
        Id = id;
        Trigger = trigger;
        Content = content;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Modal";

    /// <summary>The component that acts as the trigger to open the modal.</summary>
    [ChildSlot]
    [BuilderProperty("trigger", Required = true, Order = 1)]
    public Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode Trigger { get; set; }

    /// <summary>The component to be displayed inside the modal.</summary>
    [ChildSlot]
    [BuilderProperty("content", Required = true, Order = 2)]
    public Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode Content { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates a <see cref="Modal"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Modal"/> instance.</returns>
    public static Modal FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Modal>(json, options);
}
