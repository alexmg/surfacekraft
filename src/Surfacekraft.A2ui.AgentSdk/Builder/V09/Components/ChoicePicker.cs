using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>An A2UI v0.9 component that allows selecting one or more options from a list.</summary>
public class ChoicePicker : ComponentBuilderNode
{
    /// <summary>Initializes a new instance of the <see cref="ChoicePicker"/> class for deserialization.</summary>
    protected ChoicePicker()
    {
        Options = [];
        Value = null!;
    }

    /// <summary>Initializes a new <see cref="ChoicePicker"/> component.</summary>
    /// <param name="options">The list of available options to choose from.</param>
    /// <param name="value">The list of currently selected option values (typically bound to a string array in the data model).</param>
    /// <param name="label">Optional label for the group of options.</param>
    /// <param name="variant">Optional selection behavior variant; defaults to <see cref="ChoicePickerVariant.MutuallyExclusive"/>.</param>
    /// <param name="displayStyle">Optional display style; defaults to <see cref="ChoicePickerDisplayStyle.Checkbox"/>.</param>
    /// <param name="filterable">If <see langword="true"/>, displays a search input to filter options; defaults to <see langword="false"/>.</param>
    /// <param name="id">Optional component identifier.</param>
    /// <param name="weight">Optional relative flex weight when placed inside a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="accessibility">Optional accessibility attributes for assistive technologies.</param>
    /// <param name="checks">Optional client-side validation rules applied to this input.</param>
    public ChoicePicker(
        IEnumerable<ChoicePickerOption> options,
        DynamicStringList value,
        DynamicString? label = null,
        OpenEnum<ChoicePickerVariant>? variant = null,
        OpenEnum<ChoicePickerDisplayStyle>? displayStyle = null,
        bool? filterable = false,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Options = options.ToList();
        Value = value;
        Label = label;
        Variant = variant ?? ChoicePickerVariant.MutuallyExclusive;
        DisplayStyle = displayStyle ?? ChoicePickerDisplayStyle.Checkbox;
        Filterable = filterable;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    /// <inheritdoc />
    public override string Component => "ChoicePicker";

    /// <summary>The relative weight of this component within a <see cref="Row"/> or <see cref="Column"/> (similar to CSS <c>flex-grow</c>).</summary>
    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    /// <summary>Optional accessibility attributes for assistive technologies.</summary>
    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>Optional client-side validation rules applied to this choice picker.</summary>
    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>Optional label for the group of options.</summary>
    [BuilderProperty("label", Order = 4)]
    public DynamicString? Label { get; set; }

    /// <summary>Selection behavior hint; defaults to <see cref="ChoicePickerVariant.MutuallyExclusive"/>.</summary>
    [BuilderProperty("variant", Order = 5)]
    public OpenEnum<ChoicePickerVariant>? Variant { get; set; } = ChoicePickerVariant.MutuallyExclusive;

    /// <summary>The list of available options to choose from.</summary>
    [BuilderProperty("options", Required = true, Order = 6)]
    public IReadOnlyList<ChoicePickerOption> Options { get; set; }

    /// <summary>The list of currently selected option values.</summary>
    [BuilderProperty("value", Required = true, Order = 7)]
    public DynamicStringList Value { get; set; }

    /// <summary>The display style of the choice picker; defaults to <see cref="ChoicePickerDisplayStyle.Checkbox"/>.</summary>
    [BuilderProperty("displayStyle", ValidationAliases = ["display_style"], Order = 8)]
    public OpenEnum<ChoicePickerDisplayStyle>? DisplayStyle { get; set; } = ChoicePickerDisplayStyle.Checkbox;

    /// <summary>If <see langword="true"/>, displays a search input to filter the available options; defaults to <see langword="false"/>.</summary>
    [BuilderProperty("filterable", Order = 9)]
    public bool? Filterable { get; set; } = false;

    /// <summary>Deserializes and validates a <see cref="ChoicePicker"/> component from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="ChoicePicker"/> instance.</returns>
    public static ChoicePicker FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ChoicePicker>(json, options);
}
