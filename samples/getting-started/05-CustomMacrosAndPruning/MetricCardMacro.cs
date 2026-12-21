using Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

namespace CustomMacrosAndPruning;

/// <summary>
/// Server-side v1.0 composite macro that expands a compact <c>MetricCard</c> invocation into
/// standard Basic Catalog primitives (<c>Card</c>, <c>Column</c>, <c>Text</c>, optional <c>Button</c>).
/// </summary>
public static class MetricCardMacro
{
    public static MacroDefinition Create() => new(
        name: "MetricCard",
        parameters:
        [
            new MacroParameter("label", MacroParameterKind.DynamicString, Required: true),
            new MacroParameter("value", MacroParameterKind.DynamicString, Required: true),
            new MacroParameter("caption", MacroParameterKind.DynamicString, Required: false),
            new MacroParameter("onRefresh", MacroParameterKind.Action, Required: false),
        ],
        description: "Compact KPI tile displaying a metric label, prominent value, optional caption, and optional refresh button.",
        targetVersion: MacroVersionFamily.V10,
        expand: ctx =>
        {
            var children = new List<MacroNode>
            {
                new("Text", new Dictionary<string, object?> { ["text"] = ctx.Get("label"), ["variant"] = "caption" }),
                new("Text", new Dictionary<string, object?> { ["text"] = ctx.Get("value"), ["variant"] = "body" }),
            };

            if (ctx.Get("caption") is { } caption)
            {
                children.Add(new("Text", new Dictionary<string, object?> { ["text"] = caption, ["variant"] = "caption" }));
            }

            if (ctx.GetOptionalAction("onRefresh") is { } onRefresh)
            {
                children.Add(new(
                    "Button",
                    new Dictionary<string, object?>
                    {
                        ["action"] = onRefresh,
                        ["variant"] = "borderless",
                        ["child"] = new MacroNode("Text", new Dictionary<string, object?> { ["text"] = "Refresh" }),
                    }));
            }

            return new MacroNode(
                "Card",
                new Dictionary<string, object?>
                {
                    ["child"] = new MacroNode("Column", new Dictionary<string, object?> { ["children"] = children }),
                });
        });
}
