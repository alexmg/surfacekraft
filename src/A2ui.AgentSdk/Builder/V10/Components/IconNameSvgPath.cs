using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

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
