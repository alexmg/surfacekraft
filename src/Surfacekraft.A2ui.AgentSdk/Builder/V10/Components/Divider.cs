using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 visual separator line with horizontal or vertical orientation.</summary>
public class Divider : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="Divider"/> component.</summary>
    /// <param name="axis">Optional orientation of the divider (defaults to <see cref="DividerAxis.Horizontal"/>).</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public Divider(
        OpenEnum<DividerAxis>? axis = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        Id = id;
        Axis = axis ?? DividerAxis.Horizontal;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "Divider";

    /// <summary>Orientation of the divider (defaults to <see cref="DividerAxis.Horizontal"/>).</summary>
    [BuilderProperty("axis", Order = 1)]
    public OpenEnum<DividerAxis>? Axis { get; set; } = DividerAxis.Horizontal;

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

    /// <summary>Deserializes and validates a <see cref="Divider"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="Divider"/> instance.</returns>
    public static Divider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Divider>(json, options);
}
