using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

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
