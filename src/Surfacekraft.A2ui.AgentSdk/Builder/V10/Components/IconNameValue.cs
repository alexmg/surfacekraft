using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// Union value for v1.0 <see cref="Icon.Name"/>: standard <see cref="IconName"/>,
/// custom <see cref="IconNameSvgPath"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.
/// </summary>
public sealed class IconNameValue : IBuilderValue
{
    /// <summary>The standard catalog icon name, when represented as an open enum.</summary>
    public OpenEnum<IconName>? StandardIcon { get; }

    /// <summary>The custom SVG path descriptor, when represented as an inline icon path.</summary>
    public IconNameSvgPath? SvgPath { get; }

    /// <summary>The data binding resolving to the icon name, when bound to the data model.</summary>
    public DataBinding? Binding { get; }

    /// <summary>The function call computing the icon name, when evaluated dynamically.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a new <see cref="IconNameValue"/> from an open <see cref="IconName"/> value.</summary>
    /// <param name="icon">The standard or custom open icon name.</param>
    public IconNameValue(OpenEnum<IconName> icon) => StandardIcon = icon;

    /// <summary>Initializes a new <see cref="IconNameValue"/> from a standard <see cref="IconName"/> enum value.</summary>
    /// <param name="icon">The standard catalog icon name.</param>
    public IconNameValue(IconName icon) => StandardIcon = icon;

    /// <summary>Initializes a new <see cref="IconNameValue"/> from a custom SVG path icon descriptor.</summary>
    /// <param name="svgPath">The custom SVG path descriptor.</param>
    public IconNameValue(IconNameSvgPath svgPath)
    {
        ArgumentNullException.ThrowIfNull(svgPath);
        SvgPath = svgPath;
    }

    /// <summary>Initializes a new <see cref="IconNameValue"/> from a data binding.</summary>
    /// <param name="binding">The data binding resolving to the icon name.</param>
    public IconNameValue(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a new <see cref="IconNameValue"/> from a function call.</summary>
    /// <param name="call">The function call computing the icon name.</param>
    public IconNameValue(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Converts a standard <see cref="IconName"/> to an <see cref="IconNameValue"/>.</summary>
    /// <param name="icon">The standard icon name.</param>
    /// <returns>An <see cref="IconNameValue"/> wrapping <paramref name="icon"/>.</returns>
    public static implicit operator IconNameValue(IconName icon) => new(icon);

    /// <summary>Converts an open <see cref="IconName"/> enum value to an <see cref="IconNameValue"/>.</summary>
    /// <param name="icon">The open icon name.</param>
    /// <returns>An <see cref="IconNameValue"/> wrapping <paramref name="icon"/>.</returns>
    public static implicit operator IconNameValue(OpenEnum<IconName> icon) => new(icon);

    /// <summary>Parses a known icon name wire string into an <see cref="IconNameValue"/>.</summary>
    /// <param name="iconName">The standard icon name string.</param>
    /// <returns>An <see cref="IconNameValue"/> representing <paramref name="iconName"/>.</returns>
    public static implicit operator IconNameValue(string iconName) => new(OpenEnum<IconName>.Parse(iconName, allowUnknown: false));

    /// <summary>Converts an <see cref="IconNameSvgPath"/> to an <see cref="IconNameValue"/>.</summary>
    /// <param name="svgPath">The custom SVG path descriptor.</param>
    /// <returns>An <see cref="IconNameValue"/> wrapping <paramref name="svgPath"/>.</returns>
    public static implicit operator IconNameValue(IconNameSvgPath svgPath) => new(svgPath);

    /// <summary>Converts a <see cref="DataBinding"/> to an <see cref="IconNameValue"/>.</summary>
    /// <param name="binding">The data binding.</param>
    /// <returns>An <see cref="IconNameValue"/> wrapping <paramref name="binding"/>.</returns>
    public static implicit operator IconNameValue(DataBinding binding) => new(binding);

    /// <summary>Converts a <see cref="FunctionCall"/> to an <see cref="IconNameValue"/>.</summary>
    /// <param name="call">The function call.</param>
    /// <returns>An <see cref="IconNameValue"/> wrapping <paramref name="call"/>.</returns>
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

    /// <summary>Deserializes and validates an <see cref="IconNameValue"/> from JSON.</summary>
    /// <param name="node">The JSON node representing an icon name string, SVG path object, binding, or function call.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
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
