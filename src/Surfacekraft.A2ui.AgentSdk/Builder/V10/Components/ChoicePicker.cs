using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 input component allowing the user to select one or more options from a list.</summary>
public class ChoicePicker : ComponentBuilderNode
{
    /// <summary>Initializes a new <see cref="ChoicePicker"/> instance for deserialization or subclassing.</summary>
    protected ChoicePicker()
    {
        Options = [];
        Value = null!;
    }

    /// <summary>Initializes a new <see cref="ChoicePicker"/> component.</summary>
    /// <param name="options">The available options to choose from.</param>
    /// <param name="value">The list of currently selected option values (typically bound to a string array in the data model).</param>
    /// <param name="label">Optional label for the group of options.</param>
    /// <param name="variant">Optional selection cardinality hint (defaults to <see cref="ChoicePickerVariant.MutuallyExclusive"/>).</param>
    /// <param name="displayStyle">Optional visual presentation style (defaults to <see cref="ChoicePickerDisplayStyle.Checkbox"/>).</param>
    /// <param name="filterable">Optional flag showing a search input to filter options (defaults to <see langword="false"/>).</param>
    /// <param name="id">Optional author-supplied component identifier.</param>
    /// <param name="weight">Optional relative flex-grow weight within a <see cref="Row"/> or <see cref="Column"/>.</param>
    /// <param name="catalogId">Optional per-component catalog ID override (<c>@catalogId</c>).</param>
    /// <param name="accessibility">Optional accessibility attributes (<c>@accessibility</c>).</param>
    /// <param name="checks">Optional validation check rules (<c>@checks</c>).</param>
    /// <param name="extensions">Optional UAX #31 vendor extension entries (<c>@metadata.extensions</c>).</param>
    public ChoicePicker(
        IEnumerable<ChoicePickerOption> options,
        DynamicStringList value,
        DynamicString? label = null,
        OpenEnum<ChoicePickerVariant>? variant = null,
        OpenEnum<ChoicePickerDisplayStyle>? displayStyle = null,
        bool? filterable = false,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null,
        IDictionary<string, JsonNode?>? extensions = null)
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
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override string Component => "ChoicePicker";

    /// <summary>Optional label for the group of options.</summary>
    [BuilderProperty("label", Order = 1)]
    public DynamicString? Label { get; set; }

    /// <summary>Selection behavior hint (defaults to <see cref="ChoicePickerVariant.MutuallyExclusive"/>).</summary>
    [BuilderProperty("variant", Order = 2)]
    public OpenEnum<ChoicePickerVariant>? Variant { get; set; } = ChoicePickerVariant.MutuallyExclusive;

    /// <summary>The list of available options to choose from.</summary>
    [BuilderProperty("options", Required = true, Order = 3)]
    public IReadOnlyList<ChoicePickerOption> Options { get; set; }

    /// <summary>The list of currently selected option values.</summary>
    [BuilderProperty("value", Required = true, Order = 4)]
    public DynamicStringList Value { get; set; }

    /// <summary>Display style for the options (defaults to <see cref="ChoicePickerDisplayStyle.Checkbox"/>).</summary>
    [BuilderProperty("displayStyle", ValidationAliases = ["display_style"], Order = 5)]
    public OpenEnum<ChoicePickerDisplayStyle>? DisplayStyle { get; set; } = ChoicePickerDisplayStyle.Checkbox;

    /// <summary>When <see langword="true"/>, displays a search input to filter the options (defaults to <see langword="false"/>).</summary>
    [BuilderProperty("filterable", Order = 6)]
    public bool? Filterable { get; set; } = false;

    /// <summary>Relative flex-grow weight when a direct descendant of a <see cref="Row"/> or <see cref="Column"/>.</summary>
    [BuilderProperty("weight", Order = 7)]
    public double? Weight { get; set; }

    /// <summary>Optional validation check rules applied to this choice picker (<c>@checks</c>).</summary>
    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 8)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    /// <summary>Deserializes and validates a <see cref="ChoicePicker"/> component from JSON.</summary>
    /// <param name="json">The wire-format component JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="ChoicePicker"/> instance.</returns>
    public static ChoicePicker FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ChoicePicker>(json, options);
}
