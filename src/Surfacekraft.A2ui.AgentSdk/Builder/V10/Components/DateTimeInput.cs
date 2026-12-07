using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 input component for selecting a date and/or time value in ISO 8601 format.</summary>
public class DateTimeInput : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="DateTimeInput"/> instance for deserialization or subclassing.</summary>
    protected DateTimeInput()
    {
        Value = null!;
    }

    /// <summary>Initializes a new <see cref="DateTimeInput"/> component.</summary>
    /// <param name="value">The selected date and/or time value in ISO 8601 format (use <c>""</c> if unset).</param>
    /// <param name="enableDate">Optional flag enabling date selection (defaults to <see langword="false"/>).</param>
    /// <param name="enableTime">Optional flag enabling time selection (defaults to <see langword="false"/>).</param>
    /// <param name="min">Optional minimum allowed date/time in ISO 8601 format.</param>
    /// <param name="max">Optional maximum allowed date/time in ISO 8601 format.</param>
    /// <param name="label">Optional text label for the input field.</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="checks">Optional validation check rules (<c>@checks</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public DateTimeInput(
        DynamicString value,
        bool? enableDate = false,
        bool? enableTime = false,
        DynamicValue? min = null,
        DynamicValue? max = null,
        DynamicString? label = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Value = value;
        EnableDate = enableDate;
        EnableTime = enableTime;
        Min = min;
        Max = max;
        Label = label;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "DateTimeInput";

    /// <summary>Selected date and/or time value in ISO 8601 format.</summary>
    [BuilderProperty("value", Required = true, Order = 1)]
    public DynamicString Value { get; set; }

    /// <summary>When <see langword="true"/>, allows the user to select a date (defaults to <see langword="false"/>).</summary>
    [BuilderProperty("enableDate", ValidationAliases = ["enable_date"], Order = 2)]
    public bool? EnableDate { get; set; } = false;

    /// <summary>When <see langword="true"/>, allows the user to select a time (defaults to <see langword="false"/>).</summary>
    [BuilderProperty("enableTime", ValidationAliases = ["enable_time"], Order = 3)]
    public bool? EnableTime { get; set; } = false;

    /// <summary>Optional minimum allowed date/time in ISO 8601 format.</summary>
    [BuilderProperty("min", Order = 4)]
    public DynamicValue? Min { get; set; }

    /// <summary>Optional maximum allowed date/time in ISO 8601 format.</summary>
    [BuilderProperty("max", Order = 5)]
    public DynamicValue? Max { get; set; }

    /// <summary>Optional text label for the input field.</summary>
    [BuilderProperty("label", Order = 6)]
    public DynamicString? Label { get; set; }

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 7)]
    public double? Weight { get; set; }

    /// <summary>Optional validation check rules applied to this input (<c>@checks</c>).</summary>
    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 8)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>Deserializes and validates a <see cref="DateTimeInput"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DateTimeInput"/> instance.</returns>
    public static DateTimeInput FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DateTimeInput>(json, options);
}
