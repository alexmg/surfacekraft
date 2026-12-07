using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Custom SVG path icon descriptor.</summary>
public sealed class IconNameSvgPath : BuilderBaseModel
{
    internal IconNameSvgPath()
    {
        SvgPath = string.Empty;
    }

    /// <summary>Initializes a new <see cref="IconNameSvgPath"/> descriptor.</summary>
    /// <param name="svgPath">The SVG path data string.</param>
    public IconNameSvgPath(string svgPath)
    {
        ArgumentNullException.ThrowIfNull(svgPath);
        SvgPath = svgPath;
    }

    /// <summary>The SVG path data string representing the custom icon.</summary>
    [BuilderProperty("svgPath", ValidationAliases = ["svg_path"], Required = true)]
    public string SvgPath { get; set; }

    /// <summary>Deserializes and validates an <see cref="IconNameSvgPath"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="IconNameSvgPath"/> instance.</returns>
    public static IconNameSvgPath FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<IconNameSvgPath>(json, options);
}
