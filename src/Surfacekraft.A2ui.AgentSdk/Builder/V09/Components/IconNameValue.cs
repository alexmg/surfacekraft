using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Union value for <see cref="Icon.Name"/>: standard <see cref="IconName"/>, custom <see cref="IconNameSvgPath"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class IconNameValue : IBuilderValue
{
    /// <summary>The standard catalog icon name, if this instance holds an enum icon name.</summary>
    public OpenEnum<IconName>? StandardIcon { get; }

    /// <summary>The custom SVG path descriptor, if this instance holds an SVG path.</summary>
    public IconNameSvgPath? SvgPath { get; }

    /// <summary>The data binding, if this instance is bound to the data model.</summary>
    public DataBinding? Binding { get; }

    /// <summary>The client-side function call, if this instance is computed dynamically.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes an <see cref="IconNameValue"/> from an <see cref="OpenEnum{TEnum}"/> icon name.</summary>
    /// <param name="icon">The open-enum icon name.</param>
    public IconNameValue(OpenEnum<IconName> icon) => StandardIcon = icon;

    /// <summary>Initializes an <see cref="IconNameValue"/> from a standard <see cref="IconName"/>.</summary>
    /// <param name="icon">The standard icon name.</param>
    public IconNameValue(IconName icon) => StandardIcon = icon;

    /// <summary>Initializes an <see cref="IconNameValue"/> from a custom SVG path descriptor.</summary>
    /// <param name="svgPath">The custom SVG path descriptor.</param>
    public IconNameValue(IconNameSvgPath svgPath)
    {
        ArgumentNullException.ThrowIfNull(svgPath);
        SvgPath = svgPath;
    }

    /// <summary>Initializes an <see cref="IconNameValue"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public IconNameValue(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes an <see cref="IconNameValue"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The client-side function call returning an icon name.</param>
    public IconNameValue(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Implicitly converts an <see cref="IconName"/> to an <see cref="IconNameValue"/>.</summary>
    /// <param name="icon">The standard icon name.</param>
    public static implicit operator IconNameValue(IconName icon) => new(icon);

    /// <summary>Implicitly converts an <see cref="OpenEnum{TEnum}"/> icon name to an <see cref="IconNameValue"/>.</summary>
    /// <param name="icon">The open-enum icon name.</param>
    public static implicit operator IconNameValue(OpenEnum<IconName> icon) => new(icon);

    /// <summary>Implicitly converts a wire icon name string to an <see cref="IconNameValue"/>.</summary>
    /// <param name="iconName">The wire icon name string.</param>
    public static implicit operator IconNameValue(string iconName) => new(OpenEnum<IconName>.Parse(iconName, allowUnknown: false));

    /// <summary>Implicitly converts an <see cref="IconNameSvgPath"/> to an <see cref="IconNameValue"/>.</summary>
    /// <param name="svgPath">The custom SVG path descriptor.</param>
    public static implicit operator IconNameValue(IconNameSvgPath svgPath) => new(svgPath);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to an <see cref="IconNameValue"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public static implicit operator IconNameValue(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to an <see cref="IconNameValue"/>.</summary>
    /// <param name="call">The client-side function call.</param>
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

    /// <summary>Deserializes and validates an <see cref="IconNameValue"/> from a wire <see cref="JsonNode"/>.</summary>
    /// <param name="node">The wire-format JSON node.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="IconNameValue"/> instance.</returns>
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
