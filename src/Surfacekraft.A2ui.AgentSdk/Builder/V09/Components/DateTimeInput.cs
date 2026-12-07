using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 input component for selecting an ISO 8601 date and/or time value.</summary>
public class DateTimeInput : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="DateTimeInput"/> class for deserialization.</summary>
    protected DateTimeInput()
    {
        Value = null!;
    }

    /// <summary>Initializes a new <see cref="DateTimeInput"/> component.</summary>
    /// <param name="value">The selected date and/or time value in ISO 8601 format (or empty string if unset).</param>
    /// <param name="enableDate">If <see langword="true"/>, allows date selection; defaults to <see langword="false"/>.</param>
    /// <param name="enableTime">If <see langword="true"/>, allows time selection; defaults to <see langword="false"/>.</param>
    /// <param name="min">Optional minimum allowed date/time in ISO 8601 format.</param>
    /// <param name="max">Optional maximum allowed date/time in ISO 8601 format.</param>
    /// <param name="label">Optional text label for the input field.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    /// <param name="checks">Optional client-side validation rules applied to this input.</param>
    public DateTimeInput(
        DynamicString value,
        bool? enableDate = false,
        bool? enableTime = false,
        DynamicString? min = null,
        DynamicString? max = null,
        DynamicString? label = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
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
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    /// <inheritdoc />
    public override string Component => "DateTimeInput";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Optional client-side validation rules applied to this input.</summary>
    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>The selected date and/or time value in ISO 8601 format.</summary>
    [BuilderProperty("value", Required = true, Order = 4)]
    public DynamicString Value { get; set; }

    /// <summary>Whether the user can select a date; defaults to <see langword="false"/>.</summary>
    [BuilderProperty("enableDate", ValidationAliases = ["enable_date"], Order = 5)]
    public bool? EnableDate { get; set; } = false;

    /// <summary>Whether the user can select a time; defaults to <see langword="false"/>.</summary>
    [BuilderProperty("enableTime", ValidationAliases = ["enable_time"], Order = 6)]
    public bool? EnableTime { get; set; } = false;

    /// <summary>Optional minimum allowed date/time in ISO 8601 format.</summary>
    [BuilderProperty("min", Order = 7)]
    public DynamicString? Min { get; set; }

    /// <summary>Optional maximum allowed date/time in ISO 8601 format.</summary>
    [BuilderProperty("max", Order = 8)]
    public DynamicString? Max { get; set; }

    /// <summary>Optional text label for the input field.</summary>
    [BuilderProperty("label", Order = 9)]
    public DynamicString? Label { get; set; }

    /// <summary>Deserializes and validates a <see cref="DateTimeInput"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DateTimeInput"/> instance.</returns>
    public static DateTimeInput FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DateTimeInput>(json, options);
}
