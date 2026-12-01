using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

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
