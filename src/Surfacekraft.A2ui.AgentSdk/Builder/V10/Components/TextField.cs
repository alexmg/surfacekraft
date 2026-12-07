using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 text input component supporting single-line, multi-line, numeric, and obscured entry.</summary>
public class TextField : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="TextField"/> instance for deserialization or subclassing.</summary>
    protected TextField()
    {
        Label = null!;
        Value = null!;
    }

    /// <summary>Initializes a new <see cref="TextField"/> component.</summary>
    /// <param name="label">The descriptive label for the text field.</param>
    /// <param name="value">The text field value (two-way bound when a <see cref="DataBinding"/>).</param>
    /// <param name="placeholder">Optional placeholder text shown when the field is empty.</param>
    /// <param name="variant">Optional input field variant; defaults to <see cref="TextFieldVariant.ShortText"/>.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="checks">Optional client-side validation rules (<c>@checks</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public TextField(
        DynamicString label,
        DynamicString value,
        DynamicString? placeholder = null,
        OpenEnum<TextFieldVariant>? variant = null,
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
        Placeholder = placeholder;
        Variant = variant ?? TextFieldVariant.ShortText;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "TextField";

    /// <summary>The label text displayed for the input field.</summary>
    [BuilderProperty("label", Required = true, Order = 1)]
    public DynamicString Label { get; set; }

    /// <summary>The text value of the field.</summary>
    [BuilderProperty("value", Required = true, Order = 2)]
    public DynamicString Value { get; set; }

    /// <summary>Optional hint text displayed when the input field is empty.</summary>
    [BuilderProperty("placeholder", Order = 3)]
    public DynamicString? Placeholder { get; set; }

    /// <summary>The type of text input to render; defaults to <see cref="TextFieldVariant.ShortText"/>.</summary>
    [BuilderProperty("variant", Order = 4)]
    public OpenEnum<TextFieldVariant>? Variant { get; set; } = TextFieldVariant.ShortText;

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 5)]
    public double? Weight { get; set; }

    /// <summary>Validation rules evaluated against the text field value (<c>@checks</c>).</summary>
    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 6)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>Deserializes and validates a <see cref="TextField"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="TextField"/> instance.</returns>
    public static TextField FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TextField>(json, options);
}
