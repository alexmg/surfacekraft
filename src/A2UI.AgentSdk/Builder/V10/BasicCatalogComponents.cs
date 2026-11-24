using System.Text.Json.Nodes;
using A2UI.AgentSdk.Exceptions;

namespace A2UI.AgentSdk.Builder.V10;

/// <summary>Registry for A2UI v1.0 Basic Catalog component builder types.</summary>
public static class BasicCatalogV10
{
    public const string CatalogId = "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json";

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

    public static A2UI.AgentSdk.Builder.ComponentBuilderNode FromJson(
        JsonObject json,
        BuilderValidationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        return BuilderSerializer.DeserializeComponentNode(
            json,
            typeof(ComponentBuilderNode),
            options ?? BuilderValidationOptions.Strict,
            typeof(BasicCatalogV10),
            "component");
    }
}

// =============================================================================
// Item Models (v1.0)
// =============================================================================

/// <summary>Custom SVG path icon descriptor (v1.0).</summary>
public sealed class IconNameSvgPath : BuilderBaseModel
{
    internal IconNameSvgPath()
    {
        SvgPath = null!;
    }

    public IconNameSvgPath(DynamicString svgPath)
    {
        ArgumentNullException.ThrowIfNull(svgPath);
        SvgPath = svgPath;
    }

    [BuilderProperty("svgPath", ValidationAliases = ["svg_path"], Required = true)]
    public DynamicString SvgPath { get; set; }

    public static IconNameSvgPath FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<IconNameSvgPath>(json, options);
}

/// <summary>
/// Union value for v1.0 <see cref="Icon.Name"/>: standard <see cref="IconName"/>,
/// custom <see cref="IconNameSvgPath"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.
/// </summary>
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

            if (obj.ContainsKey("@path"))
            {
                return new IconNameValue(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new IconNameValue(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected IconName string, IconNameSvgPath, DataBinding (@path), or FunctionCall (@call) for Icon.name.");
    }
}

/// <summary>Defines a tab with a <see cref="Title"/> and a <see cref="Child"/> component (v1.0).</summary>
public sealed class TabItem : BuilderBaseModel
{
    internal TabItem()
    {
        Title = null!;
        Child = null!;
    }

    public TabItem(DynamicString title, A2UI.AgentSdk.Builder.ComponentBuilderNode child)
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
    public A2UI.AgentSdk.Builder.ComponentBuilderNode Child { get; set; }

    public static TabItem FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<TabItem>(json, options);
}

/// <summary>An option entry for <see cref="ChoicePicker"/> (v1.0).</summary>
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
// Basic Catalog Components (v1.0)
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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Id = id;
        TextValue = text;
        Variant = variant ?? TextVariant.Body;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Text";

    [BuilderProperty("text", Required = true, Order = 1)]
    public DynamicString TextValue { get; set; }

    [BuilderProperty("variant", Order = 2)]
    public OpenEnum<TextVariant>? Variant { get; set; } = TextVariant.Body;

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        Description = description;
        Fit = fit ?? ImageFit.Fill;
        Variant = variant ?? ImageVariant.MediumFeature;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Image";

    [BuilderProperty("url", Required = true, Order = 1)]
    public DynamicString Url { get; set; }

    [BuilderProperty("description", Order = 2)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("fit", Order = 3)]
    public OpenEnum<ImageFit>? Fit { get; set; } = ImageFit.Fill;

    [BuilderProperty("variant", Order = 4)]
    public OpenEnum<ImageVariant>? Variant { get; set; } = ImageVariant.MediumFeature;

    [BuilderProperty("weight", Order = 5)]
    public double? Weight { get; set; }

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Id = id;
        Name = name;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Icon";

    [BuilderProperty("name", Required = true, Order = 1)]
    public IconNameValue Name { get; set; }

    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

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
        DynamicString? posterUrl = null,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        PosterUrl = posterUrl;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Video";

    [BuilderProperty("url", Required = true, Order = 1)]
    public DynamicString Url { get; set; }

    [BuilderProperty("posterUrl", ValidationAliases = ["poster_url"], Order = 2)]
    public DynamicString? PosterUrl { get; set; }

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        Id = id;
        Url = url;
        Description = description;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "AudioPlayer";

    [BuilderProperty("url", Required = true, Order = 1)]
    public DynamicString Url { get; set; }

    [BuilderProperty("description", Order = 2)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Justify = justify ?? FlexJustify.Start;
        Align = align ?? FlexAlign.Stretch;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Row";

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 1)]
    public ChildList Children { get; set; }

    [BuilderProperty("justify", Order = 2)]
    public OpenEnum<FlexJustify>? Justify { get; set; } = FlexJustify.Start;

    [BuilderProperty("align", Order = 3)]
    public OpenEnum<FlexAlign>? Align { get; set; } = FlexAlign.Stretch;

    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Justify = justify ?? FlexJustify.Start;
        Align = align ?? FlexAlign.Stretch;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Column";

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 1)]
    public ChildList Children { get; set; }

    [BuilderProperty("justify", Order = 2)]
    public OpenEnum<FlexJustify>? Justify { get; set; } = FlexJustify.Start;

    [BuilderProperty("align", Order = 3)]
    public OpenEnum<FlexAlign>? Align { get; set; } = FlexAlign.Stretch;

    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(children);
        Id = id;
        Children = children;
        Direction = direction ?? ListDirection.Vertical;
        Align = align ?? ListAlign.Stretch;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "List";

    [ChildSlot]
    [BuilderProperty("children", Required = true, Order = 1)]
    public ChildList Children { get; set; }

    [BuilderProperty("direction", Order = 2)]
    public OpenEnum<ListDirection>? Direction { get; set; } = ListDirection.Vertical;

    [BuilderProperty("align", Order = 3)]
    public OpenEnum<ListAlign>? Align { get; set; } = ListAlign.Stretch;

    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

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
        A2UI.AgentSdk.Builder.ComponentBuilderNode child,
        string? id = null,
        double? weight = null,
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        Id = id;
        Child = child;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Card";

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public A2UI.AgentSdk.Builder.ComponentBuilderNode Child { get; set; }

    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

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
        string? catalogId = null,
        AccessibilityAttributes? accessibility = null,
        IDictionary<string, JsonNode?>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        Id = id;
        Items = tabs.ToList();
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Tabs";

    [BuilderProperty("tabs", Required = true, Order = 1)]
    public IReadOnlyList<TabItem> Items { get; set; }

    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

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
        A2UI.AgentSdk.Builder.ComponentBuilderNode trigger,
        A2UI.AgentSdk.Builder.ComponentBuilderNode content,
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

    public override string Component => "Modal";

    [ChildSlot]
    [BuilderProperty("trigger", Required = true, Order = 1)]
    public A2UI.AgentSdk.Builder.ComponentBuilderNode Trigger { get; set; }

    [ChildSlot]
    [BuilderProperty("content", Required = true, Order = 2)]
    public A2UI.AgentSdk.Builder.ComponentBuilderNode Content { get; set; }

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    public static Modal FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Modal>(json, options);
}

public class Divider : ComponentBuilderNode
{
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

    public override string Component => "Divider";

    [BuilderProperty("axis", Order = 1)]
    public OpenEnum<DividerAxis>? Axis { get; set; } = DividerAxis.Horizontal;

    [BuilderProperty("weight", Order = 2)]
    public double? Weight { get; set; }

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
        A2UI.AgentSdk.Builder.ComponentBuilderNode child,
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

    public override string Component => "Button";

    [ChildSlot]
    [BuilderProperty("child", Required = true, Order = 1)]
    public A2UI.AgentSdk.Builder.ComponentBuilderNode Child { get; set; }

    [BuilderProperty("variant", Order = 2)]
    public OpenEnum<ButtonVariant>? Variant { get; set; } = ButtonVariant.Default;

    [BuilderProperty("action", Required = true, Order = 3)]
    public A2uiAction Action { get; set; }

    [BuilderProperty("weight", Order = 4)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 5)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    public static Button FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<Button>(json, options);
}

public class TextField : ComponentBuilderNode
{
    protected TextField()
    {
        Label = null!;
        Value = null!;
    }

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

    public override string Component => "TextField";

    [BuilderProperty("label", Required = true, Order = 1)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Required = true, Order = 2)]
    public DynamicString Value { get; set; }

    [BuilderProperty("placeholder", Order = 3)]
    public DynamicString? Placeholder { get; set; }

    [BuilderProperty("variant", Order = 4)]
    public OpenEnum<TextFieldVariant>? Variant { get; set; } = TextFieldVariant.ShortText;

    [BuilderProperty("weight", Order = 5)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 6)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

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

    public override string Component => "CheckBox";

    [BuilderProperty("label", Required = true, Order = 1)]
    public DynamicString Label { get; set; }

    [BuilderProperty("value", Required = true, Order = 2)]
    public DynamicBoolean Value { get; set; }

    [BuilderProperty("weight", Order = 3)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 4)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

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

    public override string Component => "ChoicePicker";

    [BuilderProperty("label", Order = 1)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("variant", Order = 2)]
    public OpenEnum<ChoicePickerVariant>? Variant { get; set; } = ChoicePickerVariant.MutuallyExclusive;

    [BuilderProperty("options", Required = true, Order = 3)]
    public IReadOnlyList<ChoicePickerOption> Options { get; set; }

    [BuilderProperty("value", Required = true, Order = 4)]
    public DynamicStringList Value { get; set; }

    [BuilderProperty("displayStyle", ValidationAliases = ["display_style"], Order = 5)]
    public OpenEnum<ChoicePickerDisplayStyle>? DisplayStyle { get; set; } = ChoicePickerDisplayStyle.Checkbox;

    [BuilderProperty("filterable", Order = 6)]
    public bool? Filterable { get; set; } = false;

    [BuilderProperty("weight", Order = 7)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 8)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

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
        double? steps = null,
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
        Max = max;
        Value = value;
        Min = min;
        Steps = steps;
        Label = label;
        Weight = weight;
        if (catalogId is not null) CatalogId = catalogId;
        Accessibility = accessibility;
        Checks = checks?.ToList();
        if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
    }

    public override string Component => "Slider";

    [BuilderProperty("label", Order = 1)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("min", Order = 2)]
    public double? Min { get; set; } = 0;

    [BuilderProperty("max", Required = true, Order = 3)]
    public double Max { get; set; }

    [BuilderProperty("value", Required = true, Order = 4)]
    public DynamicNumber Value { get; set; }

    [BuilderProperty("steps", Order = 5)]
    public double? Steps { get; set; }

    [BuilderProperty("weight", Order = 6)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 7)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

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

    public override string Component => "DateTimeInput";

    [BuilderProperty("value", Required = true, Order = 1)]
    public DynamicString Value { get; set; }

    [BuilderProperty("enableDate", ValidationAliases = ["enable_date"], Order = 2)]
    public bool? EnableDate { get; set; } = false;

    [BuilderProperty("enableTime", ValidationAliases = ["enable_time"], Order = 3)]
    public bool? EnableTime { get; set; } = false;

    [BuilderProperty("min", Order = 4)]
    public DynamicValue? Min { get; set; }

    [BuilderProperty("max", Order = 5)]
    public DynamicValue? Max { get; set; }

    [BuilderProperty("label", Order = 6)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("weight", Order = 7)]
    public double? Weight { get; set; }

    [BuilderProperty("@checks", ValidationAliases = ["checks"], Order = 8)]
    public IReadOnlyList<CheckRule>? Checks { get; set; }

    public static DateTimeInput FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DateTimeInput>(json, options);
}
