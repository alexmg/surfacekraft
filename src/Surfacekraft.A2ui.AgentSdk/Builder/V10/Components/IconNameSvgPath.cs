using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Custom SVG path icon descriptor (v1.0).</summary>
public sealed class IconNameSvgPath : BuilderBaseModel
{
    internal IconNameSvgPath()
    {
        SvgPath = null!;
    }

    /// <summary>Initializes a new <see cref="IconNameSvgPath"/> descriptor.</summary>
    /// <param name="svgPath">The SVG path data string (or dynamic binding/call).</param>
    public IconNameSvgPath(DynamicString svgPath)
    {
        ArgumentNullException.ThrowIfNull(svgPath);
        SvgPath = svgPath;
    }

    /// <summary>The SVG path data for the custom icon.</summary>
    [BuilderProperty("svgPath", ValidationAliases = ["svg_path"], Required = true)]
    public DynamicString SvgPath { get; set; }

    /// <summary>Deserializes and validates an <see cref="IconNameSvgPath"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="IconNameSvgPath"/> instance.</returns>
    public static IconNameSvgPath FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<IconNameSvgPath>(json, options);
}
