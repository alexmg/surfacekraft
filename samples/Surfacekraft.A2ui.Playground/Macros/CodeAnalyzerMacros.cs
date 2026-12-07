using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

namespace Surfacekraft.A2ui.Playground.Macros;

/// <summary>
/// Server-side A2UI v1.0 macro definitions for the <c>code-analyzer/v1</c> catalog,
/// aligned with <c>samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/code-analyzer/macros.ts</c>.
/// Expands <c>OperationProgress</c>, <c>McpErrorNotice</c>, <c>ProjectHealthCard</c>,
/// <c>ComplexityHotspot</c>, <c>PackageDriftCard</c>, <c>SemanticQueryBuilder</c>, and
/// <c>DiffPreviewCard</c> into standard A2UI v1.0 primitives.
/// </summary>
public static class CodeAnalyzerMacros
{
    public static readonly IReadOnlySet<string> ExpandedMacroNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "OperationProgress",
        "McpErrorNotice",
        "ProjectHealthCard",
        "ComplexityHotspot",
        "PackageDriftCard",
        "SemanticQueryBuilder",
        "DiffPreviewCard",
    };

    public static readonly IReadOnlyList<MacroDefinition> All =
    [
        CreateOperationProgress(),
        CreateMcpErrorNotice(),
        CreateProjectHealthCard(),
        CreateComplexityHotspot(),
        CreatePackageDriftCard(),
        CreateSemanticQueryBuilder(),
        CreateDiffPreviewCard(),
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
                new MacroParameter("percent", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("indeterminate", MacroParameterKind.DynamicBoolean, Required: false),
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
        var indeterminate = ctx.Get("indeterminate");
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
                ["indeterminate"] = indeterminate,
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
            description: "Structured recovery notice for code analysis MCP errors such as NoSolutionLoaded, WorkspaceLoading, SymbolNotFound, AmbiguousSymbol, FileNotFound, or OperationTimeout. Macro: expands into standard components.",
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
        var tone = codeStr is "NoSolutionLoaded" or "WorkspaceLoading" ? "warning" : "error";
        var alertTitle = string.IsNullOrEmpty(codeStr)
            ? ToScalarString(title)
            : $"{ToScalarString(title)} ({codeStr})";

        var items = new JsonArray();
        if (Given(solution)) items.Add(KvItem("Workspace", solution));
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
                    ["variant"] = "soft",
                    ["size"] = "sm",
                    ["onClick"] = onAction,
                })) : null);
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
                new MacroParameter("maxComplexity", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("unusedSymbols", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("unusedParameters", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("warningsCount", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("errorsCount", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("linesOfCode", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("packageDrift", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("topHotspot", MacroParameterKind.DynamicString, Required: false),
            ],
            description: "Project health summary combining complexity hotspots, unused symbols, diagnostics, lines of code, and package drift from Roslyn MCP tools. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandProjectHealthCard(MacroContext ctx)
    {
        var project = ctx.Get("project");
        var status = ctx.Get("status") ?? "Analyzed";
        var topHotspot = ctx.Get("topHotspot");

        var items = new JsonArray
        {
            KvItem("Complexity hotspots", ctx.Get("complexityHotspots")),
            KvItem("Unused symbols", ctx.Get("unusedSymbols")),
            KvItem("Warnings", ctx.Get("warningsCount")),
        };

        if (Given(ctx.Get("errorsCount"))) items.Add(KvItem("Errors", ctx.Get("errorsCount")));
        if (Given(ctx.Get("maxComplexity"))) items.Add(KvItem("Max cyclomatic", ctx.Get("maxComplexity")));
        if (Given(ctx.Get("unusedParameters"))) items.Add(KvItem("Unused parameters", ctx.Get("unusedParameters")));
        if (Given(ctx.Get("linesOfCode"))) items.Add(KvItem("Lines of code", ctx.Get("linesOfCode")));
        if (Given(ctx.Get("packageDrift"))) items.Add(KvItem("Package drift", ctx.Get("packageDrift")));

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
                new MacroParameter("linesOfCode", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("methodCount", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter(
                    "severity",
                    MacroParameterKind.String,
                    Required: false,
                    EnumValues: ["low", "moderate", "high", "critical"]),
                new MacroParameter("recommendation", MacroParameterKind.DynamicString, Required: false),
            ],
            description: "Symbol complexity hotspot card showing cyclomatic complexity, lines of code, method count, file location, and refactoring guidance. Macro: expands into standard components.",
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
        if (Given(ctx.Get("linesOfCode"))) items.Add(KvItem("Lines of code", ctx.Get("linesOfCode")));
        if (Given(ctx.Get("methodCount"))) items.Add(KvItem("Methods", ctx.Get("methodCount")));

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

    private static MacroDefinition CreatePackageDriftCard() =>
        new(
            name: "PackageDriftCard",
            expand: ExpandPackageDriftCard,
            parameters:
            [
                new MacroParameter("packageId", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("versions", MacroParameterKind.StringArray, Required: true),
                new MacroParameter("projectCount", MacroParameterKind.DynamicNumber, Required: true),
                new MacroParameter("recommendedVersion", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("hasAuditFinding", MacroParameterKind.Boolean, Required: false),
                new MacroParameter("auditSummary", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter(
                    "severity",
                    MacroParameterKind.String,
                    Required: false,
                    EnumValues: ["low", "moderate", "high", "critical"]),
                new MacroParameter("actionLabel", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("onAction", MacroParameterKind.Action, Required: false),
            ],
            description: "NuGet package version drift card showing conflicting versions across projects, recommended alignment target, audit notes, and optional usage inspection action. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandPackageDriftCard(MacroContext ctx)
    {
        var packageId = ctx.Get("packageId");
        var versions = ctx.GetOptionalStringList("versions") ?? [];
        var projectCount = ctx.Get("projectCount");
        var recommendedVersion = ctx.Get("recommendedVersion");
        var hasAuditFinding = ctx.GetBool("hasAuditFinding", defaultValue: false);
        var auditSummary = ctx.Get("auditSummary");
        var severity = ctx.GetOptionalString("severity");
        var actionLabel = ctx.Get("actionLabel");
        var onAction = ctx.GetOptionalAction("onAction");

        var badgeLabel = !string.IsNullOrWhiteSpace(severity)
            ? severity
            : hasAuditFinding
                ? "audit alert"
                : versions.Count > 1
                    ? $"{versions.Count} versions"
                    : "aligned";

        var badgeColor = severity switch
        {
            "critical" or "high" => "danger",
            "moderate" => "warning",
            "low" => "info",
            _ => hasAuditFinding ? "danger" : versions.Count > 1 ? "warning" : "success",
        };

        var items = new JsonArray
        {
            KvItem("Projects affected", projectCount),
            KvItem("Detected versions", versions.Count > 0 ? string.Join(", ", versions) : "unknown"),
        };
        if (Given(recommendedVersion))
        {
            items.Add(KvItem("Target version", recommendedVersion));
        }

        return H("Card", new Dictionary<string, object?> { ["gap"] = 2.5 },
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "center", ["gap"] = 2 },
                H("Row", new Dictionary<string, object?> { ["align"] = "center", ["gap"] = 2 },
                    H("Icon", new Dictionary<string, object?> { ["name"] = "package", ["size"] = "sm", ["color"] = "primary" }),
                    H("Title", new Dictionary<string, object?> { ["text"] = packageId, ["size"] = "sm" })),
                H("Badge", new Dictionary<string, object?>
                {
                    ["label"] = badgeLabel,
                    ["color"] = badgeColor,
                    ["variant"] = "soft",
                })),
            H("KeyValueList", new Dictionary<string, object?>
            {
                ["columns"] = 2,
                ["items"] = items,
            }),
            hasAuditFinding && Given(auditSummary)
                ? H("Alert", new Dictionary<string, object?>
                {
                    ["title"] = "Package audit finding",
                    ["message"] = auditSummary,
                    ["tone"] = "warning",
                })
                : Given(auditSummary)
                    ? H("Caption", new Dictionary<string, object?> { ["text"] = auditSummary })
                    : null,
            onAction is not null
                ? H("Row", new Dictionary<string, object?> { ["justify"] = "end" },
                    H("Button", new Dictionary<string, object?>
                    {
                        ["label"] = Given(actionLabel) ? actionLabel : "Inspect package usages",
                        ["icon"] = "search",
                        ["variant"] = "soft",
                        ["size"] = "sm",
                        ["onClick"] = onAction,
                    }))
                : null);
    }

    private static MacroDefinition CreateSemanticQueryBuilder() =>
        new(
            name: "SemanticQueryBuilder",
            expand: ExpandSemanticQueryBuilder,
            parameters:
            [
                new MacroParameter("title", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("description", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("projects", MacroParameterKind.StringArray, Required: false),
                new MacroParameter("basePath", MacroParameterKind.String, Required: false),
                new MacroParameter("actionName", MacroParameterKind.String, Required: false),
                new MacroParameter("submitLabel", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("onAction", MacroParameterKind.Action, Required: false),
            ],
            description: "Interactive semantic_query form with project and symbol-kind selectors, modifier/pattern filters, attribute/parameter constraints, external-metadata checkbox, and submit action binding @path values. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandSemanticQueryBuilder(MacroContext ctx)
    {
        var title = ctx.Get("title");
        var description = ctx.Get("description");
        var projects = ctx.GetOptionalStringList("projects") ?? [];
        var rawBasePath = ctx.GetOptionalString("basePath");
        var basePath = string.IsNullOrWhiteSpace(rawBasePath)
            ? "/query"
            : "/" + rawBasePath.Trim().Trim('/');
        var actionName = ctx.GetOptionalString("actionName");
        var effectiveActionName = string.IsNullOrWhiteSpace(actionName) ? "run_semantic_query" : actionName.Trim();
        var submitLabel = ctx.Get("submitLabel");
        var onAction = ctx.GetOptionalAction("onAction");

        var projectOptions = new JsonArray
        {
            new JsonObject { ["value"] = "all", ["label"] = "All projects" },
        };
        foreach (var proj in projects)
        {
            if (!string.IsNullOrWhiteSpace(proj))
            {
                projectOptions.Add(new JsonObject { ["value"] = proj, ["label"] = proj });
            }
        }

        var kindOptions = new JsonArray
        {
            new JsonObject { ["value"] = "all", ["label"] = "All symbol kinds" },
            new JsonObject { ["value"] = "Class", ["label"] = "Class" },
            new JsonObject { ["value"] = "Interface", ["label"] = "Interface" },
            new JsonObject { ["value"] = "Method", ["label"] = "Method" },
            new JsonObject { ["value"] = "Record", ["label"] = "Record" },
            new JsonObject { ["value"] = "Struct", ["label"] = "Struct" },
            new JsonObject { ["value"] = "Enum", ["label"] = "Enum" },
            new JsonObject { ["value"] = "Property", ["label"] = "Property" },
        };

        var defaultAction = MacroAction.FromEvent(
            name: effectiveActionName,
            context: new JsonObject
            {
                ["project"] = PathNode($"{basePath}/project"),
                ["kinds"] = PathNode($"{basePath}/kinds"),
                ["modifiers"] = PathNode($"{basePath}/modifiers"),
                ["namePattern"] = PathNode($"{basePath}/namePattern"),
                ["mustHaveAttribute"] = PathNode($"{basePath}/mustHaveAttribute"),
                ["mustNotHaveParameterType"] = PathNode($"{basePath}/mustNotHaveParameterType"),
                ["includeExternal"] = PathNode($"{basePath}/includeExternal"),
            },
            family: MacroVersionFamily.V10);

        return H("Card", new Dictionary<string, object?> { ["gap"] = 3 },
            H("Column", new Dictionary<string, object?> { ["gap"] = 0.5 },
                H("Row", new Dictionary<string, object?> { ["align"] = "center", ["gap"] = 2 },
                    H("Icon", new Dictionary<string, object?> { ["name"] = "search-code", ["size"] = "sm", ["color"] = "primary" }),
                    H("Title", new Dictionary<string, object?> { ["text"] = Given(title) ? title : "Semantic query builder", ["size"] = "sm" })),
                Given(description) ? H("Text", new Dictionary<string, object?> { ["text"] = description, ["size"] = "sm", ["color"] = "secondary" }) : null),
            H("Row", new Dictionary<string, object?> { ["gap"] = 3, ["wrap"] = "wrap" },
                H("Select", new Dictionary<string, object?>
                {
                    ["label"] = "Project",
                    ["placeholder"] = "All projects",
                    ["value"] = new MacroDataBinding($"{basePath}/project", MacroVersionFamily.V10),
                    ["options"] = projectOptions,
                }),
                H("Select", new Dictionary<string, object?>
                {
                    ["label"] = "Symbol kind",
                    ["placeholder"] = "All symbol kinds",
                    ["value"] = new MacroDataBinding($"{basePath}/kinds", MacroVersionFamily.V10),
                    ["options"] = kindOptions,
                })),
            H("Row", new Dictionary<string, object?> { ["gap"] = 3, ["wrap"] = "wrap" },
                H("TextField", new Dictionary<string, object?>
                {
                    ["label"] = "Modifiers",
                    ["placeholder"] = "async, public, static",
                    ["value"] = new MacroDataBinding($"{basePath}/modifiers", MacroVersionFamily.V10),
                }),
                H("TextField", new Dictionary<string, object?>
                {
                    ["label"] = "Name pattern",
                    ["placeholder"] = "*Service*",
                    ["value"] = new MacroDataBinding($"{basePath}/namePattern", MacroVersionFamily.V10),
                })),
            H("Row", new Dictionary<string, object?> { ["gap"] = 3, ["wrap"] = "wrap" },
                H("TextField", new Dictionary<string, object?>
                {
                    ["label"] = "Must have attribute",
                    ["placeholder"] = "e.g. Obsolete",
                    ["value"] = new MacroDataBinding($"{basePath}/mustHaveAttribute", MacroVersionFamily.V10),
                }),
                H("TextField", new Dictionary<string, object?>
                {
                    ["label"] = "Must not have parameter type",
                    ["placeholder"] = "e.g. CancellationToken",
                    ["value"] = new MacroDataBinding($"{basePath}/mustNotHaveParameterType", MacroVersionFamily.V10),
                })),
            H("CheckBox", new Dictionary<string, object?>
            {
                ["label"] = "Include external metadata",
                ["value"] = new MacroDataBinding($"{basePath}/includeExternal", MacroVersionFamily.V10),
            }),
            H("Row", new Dictionary<string, object?> { ["justify"] = "end" },
                H("Button", new Dictionary<string, object?>
                {
                    ["label"] = Given(submitLabel) ? submitLabel : "Run semantic query",
                    ["icon"] = "search",
                    ["variant"] = "primary",
                    ["size"] = "sm",
                    ["onClick"] = onAction ?? defaultAction,
                })));
    }

    private static MacroDefinition CreateDiffPreviewCard() =>
        new(
            name: "DiffPreviewCard",
            expand: ExpandDiffPreviewCard,
            parameters:
            [
                new MacroParameter("filePath", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("operation", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("diff", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("project", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("hasChanges", MacroParameterKind.Boolean, Required: false),
                new MacroParameter("summary", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("hunkCount", MacroParameterKind.DynamicNumber, Required: false),
            ],
            description: "Dry-run diff preview card for organize_usings or format_document displaying file header, read-only preview badge, change summary, and unified diff CodeBlock without modifying files on disk. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandDiffPreviewCard(MacroContext ctx)
    {
        var filePath = ctx.Get("filePath");
        var operation = ctx.Get("operation");
        var project = ctx.Get("project");
        var diff = ctx.Get("diff");
        var hasChanges = ctx.GetBool("hasChanges", defaultValue: true);
        var summary = ctx.Get("summary");
        var hunkCount = ctx.Get("hunkCount");

        var fileStr = ToScalarString(filePath);
        var displayName = !string.IsNullOrWhiteSpace(fileStr) && !IsDynamic(filePath)
            ? Path.GetFileName(fileStr.Replace('\\', '/'))
            : filePath;
        if (displayName is string ds && string.IsNullOrWhiteSpace(ds))
        {
            displayName = filePath;
        }

        var metaParts = new List<string>();
        if (!IsDynamic(operation) && Given(operation)) metaParts.Add(ToScalarString(operation));
        if (!IsDynamic(project) && Given(project)) metaParts.Add(ToScalarString(project));
        if (!IsDynamic(hunkCount) && Given(hunkCount))
        {
            var hunkStr = ToScalarString(hunkCount);
            metaParts.Add(hunkStr == "1" ? "1 hunk" : $"{hunkStr} hunks");
        }

        object? subtitleObj = metaParts.Count > 0 ? string.Join(" / ", metaParts) : (Given(project) ? project : operation);

        return H("Card", new Dictionary<string, object?> { ["gap"] = 2.5 },
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "start", ["gap"] = 2 },
                H("Row", new Dictionary<string, object?> { ["align"] = "center", ["gap"] = 2 },
                    H("Icon", new Dictionary<string, object?> { ["name"] = "file-diff", ["size"] = "sm", ["color"] = "primary" }),
                    H("Column", new Dictionary<string, object?> { ["gap"] = 0.5 },
                        H("Title", new Dictionary<string, object?> { ["text"] = displayName, ["size"] = "sm" }),
                        Given(subtitleObj) ? H("Caption", new Dictionary<string, object?> { ["text"] = subtitleObj }) : null)),
                H("Badge", new Dictionary<string, object?>
                {
                    ["label"] = hasChanges ? "Preview only (not applied)" : "No changes needed",
                    ["color"] = hasChanges ? "info" : "success",
                    ["variant"] = "soft",
                })),
            !hasChanges
                ? H("Alert", new Dictionary<string, object?>
                {
                    ["title"] = "Already clean",
                    ["message"] = "No using directive or formatting changes are needed for this file.",
                    ["tone"] = "success",
                })
                : null,
            Given(summary) ? H("Text", new Dictionary<string, object?> { ["text"] = summary, ["size"] = "sm" }) : null,
            Given(diff) ? H("CodeBlock", new Dictionary<string, object?>
            {
                ["code"] = diff,
                ["language"] = "diff",
                ["filename"] = filePath,
            }) : null);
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
        if (lower.Contains("fail") || lower.Contains("error") || lower.Contains("critical"))
            return "danger";
        if (lower.Contains("load") || lower.Contains("run") || lower.Contains("warn") || lower.Contains("index") || lower.Contains("analy"))
            return "warning";
        return "info";
    }

    private static JsonObject PathNode(string path) => new() { ["@path"] = path };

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
