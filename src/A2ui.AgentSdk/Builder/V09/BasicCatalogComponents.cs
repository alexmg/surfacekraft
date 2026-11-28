using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Registry for A2UI v0.9 Basic Catalog component builder types.</summary>
public static class BasicCatalogV09
{
    public const string CatalogId = "https://a2ui.org/specification/v0_9/catalogs/basic/catalog.json";

    private static readonly Dictionary<string, Type> ComponentTypes = new(StringComparer.Ordinal)
    {
        ["Text"] = typeof(Text),
        ["Image"] = typeof(Image),
        ["Icon"] = typeof(Icon),
        ["Video"] = typeof(Video),
        ["AudioPlayer"] = typeof(AudioPlayer),
        ["Row"] = typeof(Row),
        ["Column"] = typeof(Column),
        ["List"] = typeof(List),
        ["Card"] = typeof(Card),
        ["Tabs"] = typeof(Tabs),
        ["Modal"] = typeof(Modal),
        ["Divider"] = typeof(Divider),
        ["Button"] = typeof(Button),
        ["TextField"] = typeof(TextField),
        ["CheckBox"] = typeof(CheckBox),
        ["ChoicePicker"] = typeof(ChoicePicker),
        ["Slider"] = typeof(Slider),
        ["DateTimeInput"] = typeof(DateTimeInput),
    };

    public static Type? TryGetComponentType(string componentName) =>
        ComponentTypes.TryGetValue(componentName, out var type) ? type : null;

    public static ComponentBuilderNode FromJson(JsonObject json, BuilderValidationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        return BuilderSerializer.DeserializeComponentNode(
            json,
            typeof(ComponentBuilderNode),
            options ?? BuilderValidationOptions.Strict,
            typeof(BasicCatalogV09),
            "component");
    }
}

// =============================================================================
// Item Models
// =============================================================================

/// <summary>Custom SVG path icon descriptor.</summary>
public sealed class IconNameSvgPath : BuilderBaseModel
{
    internal IconNameSvgPath()
    {
        SvgPath = string.Empty;
    }

    public IconNameSvgPath(string svgPath)
    {
        ArgumentNullException.ThrowIfNull(svgPath);
        SvgPath = svgPath;
    }

    [BuilderProperty("svgPath", ValidationAliases = ["svg_path"], Required = true)]
    public string SvgPath { get; set; }

    public static IconNameSvgPath FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<IconNameSvgPath>(json, options);
}

/// <summary>Union value for <see cref="Icon.Name"/>: standard <see cref="IconName"/>, custom <see cref="IconNameSvgPath"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class IconNameValue : IBuilderValue
{
    public OpenEnum<IconName>? StandardIcon { get; }
    public IconNameSvgPath? SvgPath { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public IconNameValue(OpenEnum<IconName> icon) => StandardIcon = icon;
    public IconNameValue(IconName icon) => StandardIcon = icon;

    public IconNameValue(IconNameSvgPath svgPath)
    {
        ArgumentNullException.ThrowIfNull(svgPath);
        SvgPath = svgPath;
    }

    public IconNameValue(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public IconNameValue(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator IconNameValue(IconName icon) => new(icon);
    public static implicit operator IconNameValue(OpenEnum<IconName> icon) => new(icon);
    public static implicit operator IconNameValue(string iconName) => new(OpenEnum<IconName>.Parse(iconName, allowUnknown: false));
    public static implicit operator IconNameValue(IconNameSvgPath svgPath) => new(svgPath);
    public static implicit operator IconNameValue(DataBinding binding) => new(binding);
    public static implicit operator IconNameValue(FunctionCall call) => new(call);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (StandardIcon.HasValue)
        {
            return JsonValue.Create(StandardIcon.Value.Value);
        }

        if (SvgPath is not null)
        {
            return SvgPath.SerializeToJson(context);
        }

        if (Binding is not null)
        {
            return Binding.SerializeToJson(context);
        }

        return Call!.SerializeToJson(context);
    }

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
    }

    public static IconNameValue FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictString(node, out var s))
        {
            return new IconNameValue(OpenEnum<IconName>.Parse(s, opts.AllowOpenEnums));
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("svgPath") || obj.ContainsKey("svg_path"))
            {
                return new IconNameValue(IconNameSvgPath.FromJson(obj, opts));
            }

            if (obj.ContainsKey("path"))
            {
                return new IconNameValue(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new IconNameValue(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected IconName string, IconNameSvgPath, DataBinding, or FunctionCall for Icon.name.");
    }
}

/// <summary>Defines a tab with a <see cref="Title"/> and a <see cref="Child"/> component.</summary>
public sealed class TabItem : BuilderBaseModel
{
    internal TabItem()
    {
        Title = null!;
        Child = null!;
    }

    public TabItem(DynamicString title, ComponentBuilderNode child)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(child);
        Title = title;
        Child = child;
    }

    [BuilderProperty("title", Required = true, Order = 0)]
    public DynamicString Title { get; set; }

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public ComponentBuilderNode Child { get; set; }

    public static TabItem FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TabItem>(json, options);
}

/// <summary>An option entry for <see cref="ChoicePicker"/>.</summary>
public sealed class ChoicePickerOption : BuilderBaseModel
{
    internal ChoicePickerOption()
    {
        Label = null!;
        Value = string.Empty;
    }

    public ChoicePickerOption(DynamicString label, string value)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        Label = label;
        Value = value;
    }

    [BuilderProperty("label", Required = true, Order = 0)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Required = true, Order = 1)]
    public string Value { get; set; }

    public static ChoicePickerOption FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ChoicePickerOption>(json, options);
}

// =============================================================================
// Basic Catalog Components (v0.9)
// =============================================================================

public class Text : ComponentBuilderNode
{
    protected Text()
    {
        TextValue = null!;
    }

    public Text(
        DynamicString text,
        OpenEnum<TextVariant>? variant = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Id = id;
        TextValue = text;
        Variant = variant ?? TextVariant.Body;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Text";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("text", Required = true, Order = 2)]
    public DynamicString TextValue { get; set; }

    [BuilderProperty("variant", Order = 3)]
    public OpenEnum<TextVariant>? Variant { get; set; } = TextVariant.Body;

    [BuilderProperty("accessibility", Order = 4)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Text FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Text>(json, options);
}

public class Image : ComponentBuilderNode
{
    protected Image()
    {
        Url = null!;
    }

    public Image(
        DynamicString url,
        DynamicString? description = null,
        OpenEnum<ImageFit>? fit = null,
        OpenEnum<ImageVariant>? variant = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        Description = description;
        Fit = fit ?? ImageFit.Fill;
        Variant = variant ?? ImageVariant.MediumFeature;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Image";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("url", Required = true, Order = 2)]
    public DynamicString Url { get; set; }

    [BuilderProperty("description", Order = 3)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("fit", Order = 4)]
    public OpenEnum<ImageFit>? Fit { get; set; } = ImageFit.Fill;

    [BuilderProperty("variant", Order = 5)]
    public OpenEnum<ImageVariant>? Variant { get; set; } = ImageVariant.MediumFeature;

    [BuilderProperty("accessibility", Order = 6)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Image FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Image>(json, options);
}

public class Icon : ComponentBuilderNode
{
    protected Icon()
    {
        Name = null!;
    }

    public Icon(
        IconNameValue name,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Id = id;
        Name = name;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Icon";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("name", Required = true, Order = 2)]
    public IconNameValue Name { get; set; }

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Icon FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Icon>(json, options);
}

public class Video : ComponentBuilderNode
{
    protected Video()
    {
        Url = null!;
    }

    public Video(
        DynamicString url,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Video";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("url", Required = true, Order = 2)]
    public DynamicString Url { get; set; }

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Video FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Video>(json, options);
}

public class AudioPlayer : ComponentBuilderNode
{
    protected AudioPlayer()
    {
        Url = null!;
    }

    public AudioPlayer(
        DynamicString url,
        DynamicString? description = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        Description = description;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "AudioPlayer";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("url", Required = true, Order = 2)]
    public DynamicString Url { get; set; }

    [BuilderProperty("description", Order = 3)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("accessibility", Order = 4)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static AudioPlayer FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AudioPlayer>(json, options);
}

public class Row : ComponentBuilderNode
{
    protected Row()
    {
        Children = null!;
    }

    public Row(
        ChildList children,
        OpenEnum<FlexJustify>? justify = null,
        OpenEnum<FlexAlign>? align = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Justify = justify ?? FlexJustify.Start;
        Align = align ?? FlexAlign.Stretch;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Row";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 2)]
    public ChildList Children { get; set; }

    [BuilderProperty("justify", Order = 3)]
    public OpenEnum<FlexJustify>? Justify { get; set; } = FlexJustify.Start;

    [BuilderProperty("align", Order = 4)]
    public OpenEnum<FlexAlign>? Align { get; set; } = FlexAlign.Stretch;

    [BuilderProperty("accessibility", Order = 5)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Row FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Row>(json, options);
}

public class Column : ComponentBuilderNode
{
    protected Column()
    {
        Children = null!;
    }

    public Column(
        ChildList children,
        OpenEnum<FlexJustify>? justify = null,
        OpenEnum<FlexAlign>? align = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Justify = justify ?? FlexJustify.Start;
        Align = align ?? FlexAlign.Stretch;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Column";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 2)]
    public ChildList Children { get; set; }

    [BuilderProperty("justify", Order = 3)]
    public OpenEnum<FlexJustify>? Justify { get; set; } = FlexJustify.Start;

    [BuilderProperty("align", Order = 4)]
    public OpenEnum<FlexAlign>? Align { get; set; } = FlexAlign.Stretch;

    [BuilderProperty("accessibility", Order = 5)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Column FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Column>(json, options);
}

public class List : ComponentBuilderNode
{
    protected List()
    {
        Children = null!;
    }

    public List(
        ChildList children,
        OpenEnum<ListDirection>? direction = null,
        OpenEnum<ListAlign>? align = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Direction = direction ?? ListDirection.Vertical;
        Align = align ?? ListAlign.Stretch;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "List";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 2)]
    public ChildList Children { get; set; }

    [BuilderProperty("direction", Order = 3)]
    public OpenEnum<ListDirection>? Direction { get; set; } = ListDirection.Vertical;

    [BuilderProperty("align", Order = 4)]
    public OpenEnum<ListAlign>? Align { get; set; } = ListAlign.Stretch;

    [BuilderProperty("accessibility", Order = 5)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static List FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<List>(json, options);
}

public class Card : ComponentBuilderNode
{
    protected Card()
    {
        Child = null!;
    }

    public Card(
        ComponentBuilderNode child,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        Id = id;
        Child = child;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Card";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 2)]
    public ComponentBuilderNode Child { get; set; }

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Card FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Card>(json, options);
}

public class Tabs : ComponentBuilderNode
{
    protected Tabs()
    {
        Items = [];
    }

    public Tabs(
        IEnumerable<TabItem> tabs,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        Id = id;
        Items = tabs.ToList();
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Tabs";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("tabs", Required = true, Order = 2)]
    public IReadOnlyList<TabItem> Items { get; set; }

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Tabs FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Tabs>(json, options);
}

public class Modal : ComponentBuilderNode
{
    protected Modal()
    {
        Trigger = null!;
        Content = null!;
    }

    public Modal(
        ComponentBuilderNode trigger,
        ComponentBuilderNode content,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(content);
        Id = id;
        Trigger = trigger;
        Content = content;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Modal";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [ChildSlot]
    [BuilderProperty("trigger", Required = true, Order = 2)]
    public ComponentBuilderNode Trigger { get; set; }

    [ChildSlot]
    [BuilderProperty("content", Required = true, Order = 3)]
    public ComponentBuilderNode Content { get; set; }

    [BuilderProperty("accessibility", Order = 4)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Modal FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Modal>(json, options);
}

public class Divider : ComponentBuilderNode
{
    public Divider(
        OpenEnum<DividerAxis>? axis = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null)
    {
        Id = id;
        Axis = axis ?? DividerAxis.Horizontal;
        Weight = weight;
        Accessibility = accessibility;
    }

    public override string Component => "Divider";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("axis", Order = 2)]
    public OpenEnum<DividerAxis>? Axis { get; set; } = DividerAxis.Horizontal;

    [BuilderProperty("accessibility", Order = 3)]
    public AccessibilityAttributes? Accessibility { get; set; }

    public static Divider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Divider>(json, options);
}

public class Button : ComponentBuilderNode
{
    protected Button()
    {
        Child = null!;
        Action = null!;
    }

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

    public override string Component => "Button";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 4)]
    public ComponentBuilderNode Child { get; set; }

    [BuilderProperty("variant", Order = 5)]
    public OpenEnum<ButtonVariant>? Variant { get; set; } = ButtonVariant.Default;

    [BuilderProperty("action", Required = true, Order = 6)]
    public A2uiAction Action { get; set; }

    public static Button FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Button>(json, options);
}

public class TextField : ComponentBuilderNode
{
    protected TextField()
    {
        Label = null!;
    }

    public TextField(
        DynamicString label,
        DynamicString? value = null,
        OpenEnum<TextFieldVariant>? variant = null,
        string? validationRegexp = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        Id = id;
        Label = label;
        Value = value;
        Variant = variant ?? TextFieldVariant.ShortText;
        ValidationRegexp = validationRegexp;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    public override string Component => "TextField";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("label", Required = true, Order = 4)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Order = 5)]
    public DynamicString? Value { get; set; }

    [BuilderProperty("variant", Order = 6)]
    public OpenEnum<TextFieldVariant>? Variant { get; set; } = TextFieldVariant.ShortText;

    [BuilderProperty("validationRegexp", ValidationAliases = ["validation_regexp"], Order = 7)]
    public string? ValidationRegexp { get; set; }

    public static TextField FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TextField>(json, options);
}

public class CheckBox : ComponentBuilderNode
{
    protected CheckBox()
    {
        Label = null!;
        Value = null!;
    }

    public CheckBox(
        DynamicString label,
        DynamicBoolean value,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Label = label;
        Value = value;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    public override string Component => "CheckBox";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("label", Required = true, Order = 4)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Required = true, Order = 5)]
    public DynamicBoolean Value { get; set; }

    public static CheckBox FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckBox>(json, options);
}

public class ChoicePicker : ComponentBuilderNode
{
    protected ChoicePicker()
    {
        Options = [];
        Value = null!;
    }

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

    public override string Component => "ChoicePicker";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("label", Order = 4)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("variant", Order = 5)]
    public OpenEnum<ChoicePickerVariant>? Variant { get; set; } = ChoicePickerVariant.MutuallyExclusive;

    [BuilderProperty("options", Required = true, Order = 6)]
    public IReadOnlyList<ChoicePickerOption> Options { get; set; }

    [BuilderProperty("value", Required = true, Order = 7)]
    public DynamicStringList Value { get; set; }

    [BuilderProperty("displayStyle", ValidationAliases = ["display_style"], Order = 8)]
    public OpenEnum<ChoicePickerDisplayStyle>? DisplayStyle { get; set; } = ChoicePickerDisplayStyle.Checkbox;

    [BuilderProperty("filterable", Order = 9)]
    public bool? Filterable { get; set; } = false;

    public static ChoicePicker FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ChoicePicker>(json, options);
}

public class Slider : ComponentBuilderNode
{
    protected Slider()
    {
        Value = null!;
    }

    public Slider(
        double max,
        DynamicNumber value,
        double? min = 0,
        DynamicString? label = null,
        string? id = null,
        double? weight = null,
        AccessibilityAttributes? accessibility = null,
        IEnumerable<CheckRule>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        Id = id;
        Max = max;
        Value = value;
        Min = min;
        Label = label;
        Weight = weight;
        Accessibility = accessibility;
        Checks = checks?.ToList();
    }

    public override string Component => "Slider";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("label", Order = 4)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("min", Order = 5)]
    public double? Min { get; set; } = 0;

    [BuilderProperty("max", Required = true, Order = 6)]
    public double Max { get; set; }

    [BuilderProperty("value", Required = true, Order = 7)]
    public DynamicNumber Value { get; set; }

    public static Slider FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Slider>(json, options);
}

public class DateTimeInput : ComponentBuilderNode
{
    protected DateTimeInput()
    {
        Value = null!;
    }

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

    public override string Component => "DateTimeInput";

    [BuilderProperty("weight", Order = 1)]
    public double? Weight { get; set; }

    [BuilderProperty("accessibility", Order = 2)]
    public AccessibilityAttributes? Accessibility { get; set; }

    [BuilderProperty("checks", Order = 3)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    [BuilderProperty("value", Required = true, Order = 4)]
    public DynamicString Value { get; set; }

    [BuilderProperty("enableDate", ValidationAliases = ["enable_date"], Order = 5)]
    public bool? EnableDate { get; set; } = false;

    [BuilderProperty("enableTime", ValidationAliases = ["enable_time"], Order = 6)]
    public bool? EnableTime { get; set; } = false;

    [BuilderProperty("min", Order = 7)]
    public DynamicString? Min { get; set; }

    [BuilderProperty("max", Order = 8)]
    public DynamicString? Max { get; set; }

    [BuilderProperty("label", Order = 9)]
    public DynamicString? Label { get; set; }

    public static DateTimeInput FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DateTimeInput>(json, options);
}
