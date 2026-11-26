using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.Transformers.Macros;

namespace A2uiPlayground.Sample;

/// <summary>
/// Server-side A2UI v1.0 macro definitions for the <c>roslyn-codelens/v1</c> catalog,
/// aligned with <c>samples/A2UI.Playground/ClientApp/src/a2ui/codelens/macros.ts</c>.
/// Expands <c>OperationProgress</c>, <c>ProjectHealthCard</c>, <c>ComplexityHotspot</c>,
/// <c>DiBindingCard</c>, <c>TestGapActionCard</c>, and <c>McpErrorNotice</c> into
/// standard A2UI v1.0 primitives.
/// </summary>
public static class CodeLensMacros
{
    public static readonly IReadOnlySet<string> ExpandedMacroNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "OperationProgress",
        "ProjectHealthCard",
        "ComplexityHotspot",
        "DiBindingCard",
        "TestGapActionCard",
        "McpErrorNotice",
    };

    public static readonly IReadOnlyList<MacroDefinition> All =
    [
        CreateOperationProgress(),
        CreateProjectHealthCard(),
        CreateComplexityHotspot(),
        CreateDiBindingCard(),
        CreateTestGapActionCard(),
        CreateMcpErrorNotice(),
    ];

    private static MacroDefinition CreateOperationProgress() =>
        new(
            name: "OperationProgress",
            expand: ExpandOperationProgress,
            parameters:
            [
                new MacroParameter("title", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("subtitle", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("status", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("tone", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("percent", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("phase", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("elapsed", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("details", MacroParameterKind.Any, Required: false),
                new MacroParameter("steps", MacroParameterKind.Any, Required: false),
            ],
            description: "Live progress card with title, subtitle, status badge, progress bar, phase timeline, and metrics. Expands into Card, Progress, Timeline, Badge, and KeyValueList.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandOperationProgress(MacroContext ctx)
    {
        var title = ctx.Get("title");
        var subtitle = ctx.Get("subtitle");
        var status = ctx.Get("status");
        var tone = ctx.Get("tone");
        var percent = ctx.Get("percent");
        var phase = ctx.Get("phase");
        var elapsed = ctx.Get("elapsed");
        var details = ctx.Get("details");
        var steps = ctx.Get("steps");

        var badgeColor = StatusBadgeColor(status);

        return H("Card", new Dictionary<string, object?> { ["gap"] = 3 },
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "start", ["gap"] = 3 },
                H("Row", new Dictionary<string, object?> { ["align"] = "center", ["gap"] = 2.5 },
                    H("Icon", new Dictionary<string, object?> { ["name"] = "cpu", ["size"] = "md", ["color"] = "primary" }),
                    H("Column", new Dictionary<string, object?> { ["gap"] = 0.5 },
                        H("Title", new Dictionary<string, object?> { ["text"] = title, ["size"] = "sm" }),
                        Given(subtitle) ? H("Caption", new Dictionary<string, object?> { ["text"] = subtitle }) : null)),
                H("Badge", new Dictionary<string, object?>
                {
                    ["label"] = status,
                    ["color"] = badgeColor,
                    ["variant"] = "soft",
                })),
            H("Progress", new Dictionary<string, object?>
            {
                ["label"] = Given(phase) ? phase : "Processing",
                ["value"] = percent,
                ["caption"] = elapsed,
                ["tone"] = Given(tone) ? tone : "accent",
            }),
            Given(details) ? H("KeyValueList", new Dictionary<string, object?>
            {
                ["items"] = details,
                ["columns"] = 2,
            }) : null,
            Given(steps) ? H("Timeline", new Dictionary<string, object?>
            {
                ["items"] = steps,
            }) : null);
    }

    private static MacroDefinition CreateProjectHealthCard() =>
        new(
            name: "ProjectHealthCard",
            expand: ExpandProjectHealthCard,
            parameters:
            [
                new MacroParameter("project", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("status", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("tone", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("complexityHotspots", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("largeClasses", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("namingViolations", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("unusedSymbols", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("reflectionUsages", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("asyncViolations", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("disposableMisuse", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("topHotspot", MacroParameterKind.DynamicString, Required: false),
            ],
            description: "Project health summary wrapping the 7 get_project_health Roslyn dimensions. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandProjectHealthCard(MacroContext ctx)
    {
        var project = ctx.Get("project");
        var status = ctx.Get("status") ?? "Analyzed";
        var topHotspot = ctx.Get("topHotspot");

        var items = new JsonArray
        {
            KvItem("Complexity hotspots", ctx.Get("complexityHotspots")),
            KvItem("Large classes", ctx.Get("largeClasses")),
            KvItem("Unused symbols", ctx.Get("unusedSymbols")),
            KvItem("Naming violations", ctx.Get("namingViolations")),
            KvItem("Async violations", ctx.Get("asyncViolations")),
            KvItem("Disposable misuse", ctx.Get("disposableMisuse")),
            KvItem("Reflection usages", ctx.Get("reflectionUsages")),
        };

        return H("Card", new Dictionary<string, object?> { ["gap"] = 3 },
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "center", ["gap"] = 2 },
                H("Row", new Dictionary<string, object?> { ["align"] = "center", ["gap"] = 2 },
                    H("Icon", new Dictionary<string, object?> { ["name"] = "folder-git-2", ["size"] = "md", ["color"] = "primary" }),
                    H("Title", new Dictionary<string, object?> { ["text"] = project, ["size"] = "sm" })),
                H("Badge", new Dictionary<string, object?>
                {
                    ["label"] = status,
                    ["color"] = StatusBadgeColor(status),
                    ["variant"] = "soft",
                })),
            H("KeyValueList", new Dictionary<string, object?>
            {
                ["columns"] = 2,
                ["items"] = items,
            }),
            Given(topHotspot) ? H("Caption", new Dictionary<string, object?> { ["text"] = JoinPrefix("Top hotspot: ", topHotspot) }) : null);
    }

    private static MacroDefinition CreateComplexityHotspot() =>
        new(
            name: "ComplexityHotspot",
            expand: ExpandComplexityHotspot,
            parameters:
            [
                new MacroParameter("symbol", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("signature", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("project", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("file", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("line", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("cyclomatic", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("cognitive", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("nestingDepth", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("severity", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("recommendation", MacroParameterKind.DynamicString, Required: false),
            ],
            description: "Method complexity hotspot card showing symbol signature, cyclomatic and cognitive complexity, nesting depth, and location. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandComplexityHotspot(MacroContext ctx)
    {
        var symbol = ctx.Get("symbol");
        var signature = ctx.Get("signature");
        var project = ctx.Get("project");
        var file = ctx.Get("file");
        var line = ctx.Get("line");
        var severity = ctx.Get("severity") ?? "high";
        var recommendation = ctx.Get("recommendation");

        var loc = Given(file) && Given(line)
            ? $"{ToScalarString(file)}:{ToScalarString(line)}"
            : Given(file) ? file : project;

        var items = new JsonArray
        {
            KvItem("Cyclomatic", ctx.Get("cyclomatic")),
        };
        if (Given(ctx.Get("cognitive")))
        {
            items.Add(KvItem("Cognitive", ctx.Get("cognitive")));
        }

        if (Given(ctx.Get("nestingDepth")))
        {
            items.Add(KvItem("Nesting", ctx.Get("nestingDepth")));
        }

        var sevStr = ToScalarString(severity);
        var sevColor = sevStr is "critical" or "high" ? "danger" : sevStr == "moderate" ? "warning" : "info";

        return H("Card", new Dictionary<string, object?> { ["gap"] = 2.5 },
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "start", ["gap"] = 2 },
                H("Column", new Dictionary<string, object?> { ["gap"] = 0.5 },
                    H("Title", new Dictionary<string, object?> { ["text"] = symbol, ["size"] = "sm" }),
                    Given(loc) ? H("Caption", new Dictionary<string, object?> { ["text"] = loc }) : null),
                H("Badge", new Dictionary<string, object?> { ["label"] = severity, ["color"] = sevColor, ["variant"] = "soft" })),
            Given(signature) ? H("Text", new Dictionary<string, object?> { ["text"] = signature, ["size"] = "sm", ["color"] = "secondary" }) : null,
            H("KeyValueList", new Dictionary<string, object?> { ["columns"] = 3, ["items"] = items }),
            Given(recommendation) ? H("Caption", new Dictionary<string, object?> { ["text"] = recommendation }) : null);
    }

    private static MacroDefinition CreateDiBindingCard() =>
        new(
            name: "DiBindingCard",
            expand: ExpandDiBindingCard,
            parameters:
            [
                new MacroParameter("service", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("implementation", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("lifetime", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("project", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("site", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("kind", MacroParameterKind.DynamicString, Required: false),
            ],
            description: "Dependency injection registration card showing service abstraction, implementation, lifetime badge, and registration site. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandDiBindingCard(MacroContext ctx)
    {
        var service = ctx.Get("service");
        var implementation = ctx.Get("implementation");
        var lifetime = ctx.Get("lifetime");
        var project = ctx.Get("project");
        var site = ctx.Get("site");
        var kind = ctx.Get("kind");

        var lifeStr = ToScalarString(lifetime);
        var lifeColor = lifeStr switch
        {
            "Singleton" => "info",
            "Scoped" => "discovery",
            "Transient" => "success",
            _ => "secondary",
        };

        var items = new JsonArray();
        if (Given(project)) items.Add(KvItem("Project", project));
        if (Given(site)) items.Add(KvItem("Site", site));
        if (Given(kind)) items.Add(KvItem("Kind", kind));

        return H("Card", new Dictionary<string, object?> { ["gap"] = 2.5 },
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "center", ["gap"] = 2 },
                H("Row", new Dictionary<string, object?> { ["align"] = "center", ["gap"] = 2 },
                    H("Icon", new Dictionary<string, object?> { ["name"] = "plug", ["size"] = "sm", ["color"] = "primary" }),
                    H("Title", new Dictionary<string, object?> { ["text"] = service, ["size"] = "sm" })),
                H("Badge", new Dictionary<string, object?> { ["label"] = lifetime, ["color"] = lifeColor, ["variant"] = "soft" })),
            Given(implementation) ? H("Text", new Dictionary<string, object?> { ["text"] = JoinPrefix("-> ", implementation), ["fontWeight"] = "medium" }) : null,
            items.Count > 0 ? H("KeyValueList", new Dictionary<string, object?> { ["columns"] = 2, ["items"] = items }) : null);
    }

    private static MacroDefinition CreateTestGapActionCard() =>
        new(
            name: "TestGapActionCard",
            expand: ExpandTestGapActionCard,
            parameters:
            [
                new MacroParameter("symbol", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("project", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("file", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("line", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("cyclomatic", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("summary", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("actionLabel", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("onAction", MacroParameterKind.Action, Required: false),
            ],
            description: "Uncovered high-risk symbol card with project, location, complexity score, and action button to generate a test skeleton. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandTestGapActionCard(MacroContext ctx)
    {
        var symbol = ctx.Get("symbol");
        var project = ctx.Get("project");
        var file = ctx.Get("file");
        var line = ctx.Get("line");
        var cyclomatic = ctx.Get("cyclomatic");
        var summary = ctx.Get("summary");
        var actionLabel = ctx.Get("actionLabel");
        var onAction = ctx.GetOptionalAction("onAction");

        var loc = Given(file) && Given(line)
            ? $"{ToScalarString(file)}:{ToScalarString(line)}"
            : Given(file) ? file : project;

        var badgeLabel = Given(cyclomatic) ? $"CC {ToScalarString(cyclomatic)}" : "Uncovered";

        return H("Card", new Dictionary<string, object?> { ["gap"] = 2.5 },
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "start", ["gap"] = 2 },
                H("Row", new Dictionary<string, object?> { ["align"] = "center", ["gap"] = 2 },
                    H("Icon", new Dictionary<string, object?> { ["name"] = "flask-conical", ["size"] = "sm", ["color"] = "warning" }),
                    H("Column", new Dictionary<string, object?> { ["gap"] = 0.5 },
                        H("Title", new Dictionary<string, object?> { ["text"] = symbol, ["size"] = "sm" }),
                        Given(loc) ? H("Caption", new Dictionary<string, object?> { ["text"] = loc }) : null)),
                H("Badge", new Dictionary<string, object?> { ["label"] = badgeLabel, ["color"] = "warning", ["variant"] = "soft" })),
            Given(summary) ? H("Text", new Dictionary<string, object?> { ["text"] = summary, ["size"] = "sm" }) : null,
            onAction is not null ? H("Row", new Dictionary<string, object?> { ["justify"] = "end", ["align"] = "center" },
                H("Button", new Dictionary<string, object?>
                {
                    ["label"] = Given(actionLabel) ? actionLabel : "Generate test skeleton",
                    ["icon"] = "sparkles",
                    ["variant"] = "primary",
                    ["size"] = "sm",
                    ["onClick"] = onAction,
                })) : null);
    }

    private static MacroDefinition CreateMcpErrorNotice() =>
        new(
            name: "McpErrorNotice",
            expand: ExpandMcpErrorNotice,
            parameters:
            [
                new MacroParameter("code", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("title", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("message", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("solution", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("hint", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("actionLabel", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("onAction", MacroParameterKind.Action, Required: false),
            ],
            description: "Structured recovery notice for Roslyn MCP analysis errors such as NoSolutionLoaded, SolutionNotTrusted, or SymbolNotFound. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandMcpErrorNotice(MacroContext ctx)
    {
        var code = ctx.Get("code");
        var title = ctx.Get("title");
        var message = ctx.Get("message");
        var solution = ctx.Get("solution");
        var hint = ctx.Get("hint");
        var actionLabel = ctx.Get("actionLabel");
        var onAction = ctx.GetOptionalAction("onAction");

        var codeStr = ToScalarString(code);
        var tone = codeStr == "SolutionNotTrusted" ? "warning" : "error";
        var alertTitle = $"{ToScalarString(title)} ({codeStr})";

        var items = new JsonArray();
        if (Given(solution)) items.Add(KvItem("Solution", solution));
        if (Given(hint)) items.Add(KvItem("Next step", hint));

        return H("Card", new Dictionary<string, object?> { ["gap"] = 2.5 },
            H("Alert", new Dictionary<string, object?>
            {
                ["title"] = alertTitle,
                ["message"] = message,
                ["tone"] = tone,
            }),
            items.Count > 0 ? H("KeyValueList", new Dictionary<string, object?> { ["items"] = items }) : null,
            onAction is not null ? H("Row", new Dictionary<string, object?> { ["justify"] = "end" },
                H("Button", new Dictionary<string, object?>
                {
                    ["label"] = Given(actionLabel) ? actionLabel : "Retry check",
                    ["variant"] = "secondary",
                    ["size"] = "sm",
                    ["onClick"] = onAction,
                })) : null);
    }

    private static object StatusBadgeColor(object? status)
    {
        if (IsDynamic(status))
        {
            return new MacroFunctionCall(
                Call: "calc",
                Args: new JsonObject
                {
                    ["expression"] = "v == 'ready' || v == 'Succeeded' ? 'success' : (v == 'failed' || v == 'Failed' ? 'danger' : 'warning')",
                    ["v"] = SerializeDynamic(status),
                },
                ProtocolFamily: MacroVersionFamily.V10);
        }

        var lower = ToScalarString(status).ToLowerInvariant();
        if (lower.Contains("ready") || lower.Contains("succeed") || lower.Contains("done") || lower.Contains("healthy") || lower.Contains("pass"))
            return "success";
        if (lower.Contains("fail") || lower.Contains("error") || lower.Contains("critical") || lower.Contains("untrusted"))
            return "danger";
        if (lower.Contains("load") || lower.Contains("run") || lower.Contains("warn") || lower.Contains("index"))
            return "warning";
        return "info";
    }

    private static JsonObject KvItem(string label, object? value) =>
        new()
        {
            ["label"] = label,
            ["value"] = SerializeDynamic(value) ?? JsonValue.Create(string.Empty),
        };

    private static object? JoinPrefix(string prefix, object? part)
    {
        if (part is null) return null;
        if (part is MacroDataBinding db)
        {
            return new MacroFunctionCall(
                Call: "formatString",
                Args: new JsonObject { ["value"] = $"{prefix}${{{db.Path}}}" },
                ProtocolFamily: MacroVersionFamily.V10);
        }

        if (part is JsonObject obj && obj["@path"] is JsonValue pv && pv.GetValueKind() == JsonValueKind.String)
        {
            return new MacroFunctionCall(
                Call: "formatString",
                Args: new JsonObject { ["value"] = $"{prefix}${{{pv.GetValue<string>()}}}" },
                ProtocolFamily: MacroVersionFamily.V10);
        }

        return $"{prefix}{ToScalarString(part)}";
    }

    private static MacroNode H(
        string component,
        IDictionary<string, object?>? props = null,
        params MacroNode?[] children)
    {
        var cleanProps = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (props is not null)
        {
            foreach (var (key, value) in props)
            {
                if (value is not null)
                {
                    cleanProps[key] = value;
                }
            }
        }

        var kids = children.Where(c => c is not null).Cast<MacroNode>().ToList();
        if (kids.Count > 0)
        {
            cleanProps["children"] = kids;
        }

        return new MacroNode(component, cleanProps, protocolFamily: MacroVersionFamily.V10);
    }

    private static bool IsDynamic(object? value) =>
        value switch
        {
            MacroDataBinding or MacroFunctionCall => true,
            JsonObject obj => obj.ContainsKey("@path") || obj.ContainsKey("@call"),
            _ => false,
        };

    private static bool Given(object? value) =>
        value switch
        {
            null => false,
            string s => s.Length > 0,
            JsonValue jv when jv.GetValueKind() == JsonValueKind.String => jv.GetValue<string>().Length > 0,
            JsonArray arr => arr.Count > 0,
            IReadOnlyCollection<object?> col => col.Count > 0,
            _ => true,
        };

    private static JsonNode? SerializeDynamic(object? value) =>
        value switch
        {
            MacroDataBinding db => db.ToJson(useV10: true),
            MacroFunctionCall fn => fn.ToJson(useV10: true),
            JsonNode jn => jn.DeepClone(),
            _ => JsonSerializer.SerializeToNode(value),
        };

    private static string ToScalarString(object? value) =>
        value switch
        {
            null => string.Empty,
            JsonValue jv => jv.ToString(),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
        };
}
