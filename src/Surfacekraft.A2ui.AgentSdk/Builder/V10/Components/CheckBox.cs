using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 input component rendering a boolean checkbox with a text label.</summary>
public class CheckBox : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="CheckBox"/> instance for deserialization or subclassing.</summary>
    protected CheckBox()
    {
        Label = null!;
        Value = null!;
    }

    /// <summary>Initializes a new <see cref="CheckBox"/> component.</summary>
    /// <param name="label">The text displayed next to the checkbox.</param>
    /// <param name="value">The checked state (<see langword="true"/> for checked, <see langword="false"/> for unchecked).</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="checks">Optional validation check rules (<c>@checks</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public CheckBox(
        DynamicString label,
        DynamicBoolean value,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Label = label;
        Value = value;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "CheckBox";

    /// <summary>The text displayed next to the checkbox.</summary>
    [BuilderProperty("label", Required = true, Order = 1)]
    public DynamicString Label { get; set; }

    /// <summary>The current checked state (<see langword="true"/> for checked, <see langword="false"/> for unchecked).</summary>
    [BuilderProperty("value", Required = true, Order = 2)]
    public DynamicBoolean Value { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    /// <summary>Optional validation check rules applied to this checkbox (<c>@checks</c>).</summary>
    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 4)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>Deserializes and validates a <see cref="CheckBox"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CheckBox"/> instance.</returns>
    public static CheckBox FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckBox>(json, options);
}
