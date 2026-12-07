import { z } from "zod";
import { tone } from "../catalog/definitions/shared";
import { defineMacro, derive, given, h, MacroExpander } from "../macros/macro";
import type { Value } from "../macros/macro";

const onAction = (description: string) => ({
  onAction: { description, parameters: z.object({}).passthrough() },
});

const statusColor = (status: unknown) =>
  derive(
    status,
    (s: string) => {
      const lower = s.toLowerCase();
      if (/(ready|succeeded|done|healthy|pass)/.test(lower)) return "success";
      if (/(fail|error|critical)/.test(lower)) return "danger";
      if (/(warn|loading|running|indexing|analy)/.test(lower)) return "warning";
      return "info";
    },
    "v == 'ready' || v == 'Succeeded' ? 'success' : (v == 'failed' || v == 'Failed' ? 'danger' : 'warning')",
  );

export const OperationProgress = defineMacro({
  name: "OperationProgress",
  description:
    "Live progress card with title, subtitle, status badge, progress bar, phase timeline, and metrics. Expands into Card, Progress, Timeline, Badge, and KeyValueList.",
  props: z.object({
    title: z.string(),
    subtitle: z.string().optional(),
    status: z.string(),
    tone: tone.optional(),
    percent: z.number().optional(),
    indeterminate: z.boolean().optional(),
    phase: z.string().optional(),
    elapsed: z.string().optional(),
    details: z
      .array(
        z.object({
          label: z.string(),
          value: z.union([z.string(), z.number()]),
          hint: z.string().optional(),
        }),
      )
      .optional(),
    steps: z
      .array(
        z.object({
          title: z.string(),
          time: z.string().optional(),
          description: z.string().optional(),
          status: z.enum(["done", "current", "upcoming"]).optional(),
          icon: z.string().optional(),
        }),
      )
      .optional(),
  }),
  expand: (p) =>
    h(
      "Card",
      { gap: 3 },
      h(
        "Row",
        { justify: "spaceBetween", align: "start", gap: 3 },
        h(
          "Row",
          { align: "center", gap: 2.5 },
          h("Icon", { name: "cpu", size: "md", color: "primary" }),
          h(
            "Column",
            { gap: 0.5 },
            h("Title", { text: p.title, size: "sm" }),
            given(p.subtitle) && h("Caption", { text: p.subtitle }),
          ),
        ),
        h("Badge", {
          label: p.status,
          color: statusColor(p.status),
          variant: "soft",
        }),
      ),
      h("Progress", {
        label: p.phase ?? "Processing",
        ...(p.percent !== undefined ? { value: p.percent } : {}),
        ...(p.indeterminate !== undefined
          ? { indeterminate: p.indeterminate }
          : {}),
        caption: p.elapsed,
        tone: p.tone ?? "accent",
      }),
      given(p.details) &&
        h("KeyValueList", {
          items: p.details,
          columns: 2,
        }),
      given(p.steps) &&
        h("Timeline", {
          items: p.steps,
        }),
    ),
});

export const McpErrorNotice = defineMacro({
  name: "McpErrorNotice",
  description:
    "Structured recovery notice for code analysis MCP errors such as NoSolutionLoaded, WorkspaceLoading, SymbolNotFound, AmbiguousSymbol, FileNotFound, or OperationTimeout. Macro: expands into standard components.",
  props: z.object({
    code: z.string(),
    title: z.string(),
    message: z.string(),
    solution: z.string().optional(),
    hint: z.string().optional(),
    actionLabel: z.string().optional(),
  }),
  events: onAction("Fires when the remediation button is clicked."),
  expand: (p) =>
    h(
      "Card",
      { gap: 2.5 },
      h("Alert", {
        title: p.code ? `${p.title} (${p.code})` : p.title,
        message: p.message,
        tone:
          p.code === "NoSolutionLoaded" || p.code === "WorkspaceLoading"
            ? "warning"
            : "error",
      }),
      given(p.solution || p.hint) &&
        h("KeyValueList", {
          items: [
            ...(p.solution ? [{ label: "Workspace", value: p.solution }] : []),
            ...(p.hint ? [{ label: "Next step", value: p.hint }] : []),
          ],
        }),
      given(p.onAction) &&
        h(
          "Row",
          { justify: "end" },
          h("Button", {
            label: p.actionLabel ?? "Retry check",
            variant: "soft",
            size: "sm",
            onClick: p.onAction,
          }),
        ),
    ),
});

export const ProjectHealthCard = defineMacro({
  name: "ProjectHealthCard",
  description:
    "Project health summary combining complexity hotspots, unused symbols, diagnostics, lines of code, and package drift from Roslyn MCP tools. Macro: expands into standard components.",
  props: z.object({
    project: z.string(),
    status: z.string().optional(),
    tone: tone.optional(),
    complexityHotspots: z.number(),
    maxComplexity: z.number().optional(),
    unusedSymbols: z.number(),
    unusedParameters: z.number().optional(),
    warningsCount: z.number(),
    errorsCount: z.number().optional(),
    linesOfCode: z.number().optional(),
    packageDrift: z.number().optional(),
    topHotspot: z.string().optional(),
  }),
  expand: (p) => {
    const label = p.status ?? "Analyzed";
    return h(
      "Card",
      { gap: 3 },
      h(
        "Row",
        { justify: "spaceBetween", align: "center", gap: 2 },
        h(
          "Row",
          { align: "center", gap: 2 },
          h("Icon", { name: "folder-git-2", size: "md", color: "primary" }),
          h("Title", { text: p.project, size: "sm" }),
        ),
        h("Badge", {
          label,
          color: statusColor(label),
          variant: "soft",
        }),
      ),
      h("KeyValueList", {
        columns: 2,
        items: [
          { label: "Complexity hotspots", value: p.complexityHotspots },
          { label: "Unused symbols", value: p.unusedSymbols },
          { label: "Warnings", value: p.warningsCount },
          ...(p.errorsCount !== undefined
            ? [{ label: "Errors", value: p.errorsCount }]
            : []),
          ...(p.maxComplexity !== undefined
            ? [{ label: "Max cyclomatic", value: p.maxComplexity }]
            : []),
          ...(p.unusedParameters !== undefined
            ? [{ label: "Unused parameters", value: p.unusedParameters }]
            : []),
          ...(p.linesOfCode !== undefined
            ? [{ label: "Lines of code", value: p.linesOfCode }]
            : []),
          ...(p.packageDrift !== undefined
            ? [{ label: "Package drift", value: p.packageDrift }]
            : []),
        ],
      }),
      given(p.topHotspot) && h("Caption", { text: `Top hotspot: ${p.topHotspot}` }),
    );
  },
});

export const ComplexityHotspot = defineMacro({
  name: "ComplexityHotspot",
  description:
    "Symbol complexity hotspot card showing cyclomatic complexity, lines of code, method count, file location, and refactoring guidance. Macro: expands into standard components.",
  props: z.object({
    symbol: z.string(),
    signature: z.string().optional(),
    project: z.string().optional(),
    file: z.string().optional(),
    line: z.number().optional(),
    cyclomatic: z.number(),
    linesOfCode: z.number().optional(),
    methodCount: z.number().optional(),
    severity: z.enum(["low", "moderate", "high", "critical"]).optional(),
    recommendation: z.string().optional(),
  }),
  expand: (p) => {
    const sev = p.severity ?? "high";
    const loc =
      p.file && p.line
        ? `${p.file}:${p.line}`
        : p.file
          ? String(p.file)
          : p.project;
    return h(
      "Card",
      { gap: 2.5 },
      h(
        "Row",
        { justify: "spaceBetween", align: "start", gap: 2 },
        h(
          "Column",
          { gap: 0.5 },
          h("Title", { text: p.symbol, size: "sm" }),
          given(loc) && h("Caption", { text: loc }),
        ),
        h("Badge", {
          label: sev,
          color:
            sev === "critical" || sev === "high"
              ? "danger"
              : sev === "moderate"
                ? "warning"
                : "info",
          variant: "soft",
        }),
      ),
      given(p.signature) &&
        h("Text", { text: p.signature, size: "sm", color: "secondary" }),
      h("KeyValueList", {
        columns: 3,
        items: [
          { label: "Cyclomatic", value: p.cyclomatic },
          ...(p.linesOfCode !== undefined
            ? [{ label: "Lines of code", value: p.linesOfCode }]
            : []),
          ...(p.methodCount !== undefined
            ? [{ label: "Methods", value: p.methodCount }]
            : []),
        ],
      }),
      given(p.recommendation) && h("Caption", { text: p.recommendation }),
    );
  },
});

export const PackageDriftCard = defineMacro({
  name: "PackageDriftCard",
  description:
    "NuGet package version drift card showing conflicting versions across projects, recommended alignment target, audit notes, and optional usage inspection action. Macro: expands into standard components.",
  props: z.object({
    packageId: z.string(),
    versions: z.array(z.string()),
    projectCount: z.number(),
    recommendedVersion: z.string().optional(),
    hasAuditFinding: z.boolean().optional(),
    auditSummary: z.string().optional(),
    severity: z.enum(["low", "moderate", "high", "critical"]).optional(),
    actionLabel: z.string().optional(),
  }),
  events: onAction(
    "Fires when clicking the button to inspect package usages across projects.",
  ),
  expand: (p) => {
    const versions = Array.isArray(p.versions) ? p.versions : [];
    const hasAudit = Boolean(p.hasAuditFinding);
    const badgeLabel =
      p.severity ??
      (hasAudit
        ? "audit alert"
        : versions.length > 1
          ? `${versions.length} versions`
          : "aligned");
    const badgeColor =
      p.severity === "critical" || p.severity === "high"
        ? "danger"
        : p.severity === "moderate"
          ? "warning"
          : p.severity === "low"
            ? "info"
            : hasAudit
              ? "danger"
              : versions.length > 1
                ? "warning"
                : "success";

    return h(
      "Card",
      { gap: 2.5 },
      h(
        "Row",
        { justify: "spaceBetween", align: "center", gap: 2 },
        h(
          "Row",
          { align: "center", gap: 2 },
          h("Icon", { name: "package", size: "sm", color: "primary" }),
          h("Title", { text: p.packageId, size: "sm" }),
        ),
        h("Badge", {
          label: badgeLabel,
          color: badgeColor,
          variant: "soft",
        }),
      ),
      h("KeyValueList", {
        columns: 2,
        items: [
          { label: "Projects affected", value: p.projectCount },
          {
            label: "Detected versions",
            value: versions.length > 0 ? versions.join(", ") : "unknown",
          },
          ...(p.recommendedVersion
            ? [{ label: "Target version", value: p.recommendedVersion }]
            : []),
        ],
      }),
      hasAudit && given(p.auditSummary)
        ? h("Alert", {
            title: "Package audit finding",
            message: p.auditSummary,
            tone: "warning",
          })
        : given(p.auditSummary)
          ? h("Caption", { text: p.auditSummary })
          : null,
      given(p.onAction) &&
        h(
          "Row",
          { justify: "end" },
          h("Button", {
            label: p.actionLabel ?? "Inspect package usages",
            icon: "search",
            variant: "soft",
            size: "sm",
            onClick: p.onAction,
          }),
        ),
    );
  },
});

export const SemanticQueryBuilder = defineMacro({
  name: "SemanticQueryBuilder",
  description:
    "Interactive semantic_query form with project and symbol-kind selectors, modifier/pattern filters, attribute/parameter constraints, external-metadata checkbox, and submit action binding @path values. Macro: expands into standard components.",
  props: z.object({
    title: z.string().optional(),
    description: z.string().optional(),
    projects: z.array(z.string()).optional(),
    basePath: z.string().optional(),
    actionName: z.string().optional(),
    submitLabel: z.string().optional(),
  }),
  events: onAction("Fires when the semantic query form is submitted."),
  expand: (p) => {
    const rawBase =
      typeof p.basePath === "string" && p.basePath.trim().length > 0
        ? p.basePath.trim().replace(/^\/+|\/+$/g, "")
        : "query";
    const basePath = `/${rawBase}`;
    const actionName =
      typeof p.actionName === "string" && p.actionName.trim().length > 0
        ? p.actionName.trim()
        : "run_semantic_query";
    const projects = Array.isArray(p.projects) ? p.projects : [];
    const projectOptions = [
      { value: "all", label: "All projects" },
      ...projects
        .filter((proj) => typeof proj === "string" && proj.trim().length > 0)
        .map((proj) => ({ value: proj, label: proj })),
    ];
    const kindOptions = [
      { value: "all", label: "All symbol kinds" },
      { value: "Class", label: "Class" },
      { value: "Interface", label: "Interface" },
      { value: "Method", label: "Method" },
      { value: "Record", label: "Record" },
      { value: "Struct", label: "Struct" },
      { value: "Enum", label: "Enum" },
      { value: "Property", label: "Property" },
    ];
    const defaultAction = {
      event: {
        name: actionName,
        context: {
          project: { "@path": `${basePath}/project` },
          kinds: { "@path": `${basePath}/kinds` },
          modifiers: { "@path": `${basePath}/modifiers` },
          namePattern: { "@path": `${basePath}/namePattern` },
          mustHaveAttribute: { "@path": `${basePath}/mustHaveAttribute` },
          mustNotHaveParameterType: {
            "@path": `${basePath}/mustNotHaveParameterType`,
          },
          includeExternal: { "@path": `${basePath}/includeExternal` },
        },
      },
    };

    return h(
      "Card",
      { gap: 3 },
      h(
        "Column",
        { gap: 0.5 },
        h(
          "Row",
          { align: "center", gap: 2 },
          h("Icon", { name: "search-code", size: "sm", color: "primary" }),
          h("Title", {
            text: given(p.title) ? p.title : "Semantic query builder",
            size: "sm",
          }),
        ),
        given(p.description) &&
          h("Text", { text: p.description, size: "sm", color: "secondary" }),
      ),
      h(
        "Row",
        { gap: 3, wrap: "wrap" },
        h("Select", {
          label: "Project",
          placeholder: "All projects",
          value: { "@path": `${basePath}/project` },
          options: projectOptions,
        }),
        h("Select", {
          label: "Symbol kind",
          placeholder: "All symbol kinds",
          value: { "@path": `${basePath}/kinds` },
          options: kindOptions,
        }),
      ),
      h(
        "Row",
        { gap: 3, wrap: "wrap" },
        h("TextField", {
          label: "Modifiers",
          placeholder: "async, public, static",
          value: { "@path": `${basePath}/modifiers` },
        }),
        h("TextField", {
          label: "Name pattern",
          placeholder: "*Service*",
          value: { "@path": `${basePath}/namePattern` },
        }),
      ),
      h(
        "Row",
        { gap: 3, wrap: "wrap" },
        h("TextField", {
          label: "Must have attribute",
          placeholder: "e.g. Obsolete",
          value: { "@path": `${basePath}/mustHaveAttribute` },
        }),
        h("TextField", {
          label: "Must not have parameter type",
          placeholder: "e.g. CancellationToken",
          value: { "@path": `${basePath}/mustNotHaveParameterType` },
        }),
      ),
      h("CheckBox", {
        label: "Include external metadata",
        value: { "@path": `${basePath}/includeExternal` },
      }),
      h(
        "Row",
        { justify: "end" },
        h("Button", {
          label: given(p.submitLabel) ? p.submitLabel : "Run semantic query",
          icon: "search",
          variant: "primary",
          size: "sm",
          onClick: p.onAction ?? defaultAction,
        }),
      ),
    );
  },
});

export const DiffPreviewCard = defineMacro({
  name: "DiffPreviewCard",
  description:
    "Dry-run diff preview card for organize_usings or format_document displaying file header, read-only preview badge, change summary, and unified diff CodeBlock without modifying files on disk. Macro: expands into standard components.",
  props: z.object({
    filePath: z.string(),
    operation: z.string(),
    diff: z.string(),
    project: z.string().optional(),
    hasChanges: z.boolean().optional(),
    summary: z.string().optional(),
    hunkCount: z.number().optional(),
  }),
  expand: (p) => {
    const hasChanges = p.hasChanges !== false;
    const fileStr = typeof p.filePath === "string" ? p.filePath : "";
    const basename =
      fileStr.split(/[\\/]/).filter(Boolean).pop() ?? p.filePath;
    const metaParts: string[] = [];
    if (typeof p.operation === "string" && p.operation.length > 0)
      metaParts.push(p.operation);
    if (typeof p.project === "string" && p.project.length > 0)
      metaParts.push(p.project);
    if (typeof p.hunkCount === "number")
      metaParts.push(p.hunkCount === 1 ? "1 hunk" : `${p.hunkCount} hunks`);
    const subtitle =
      metaParts.length > 0 ? metaParts.join(" / ") : (p.project ?? p.operation);

    return h(
      "Card",
      { gap: 2.5 },
      h(
        "Row",
        { justify: "spaceBetween", align: "start", gap: 2 },
        h(
          "Row",
          { align: "center", gap: 2 },
          h("Icon", { name: "file-diff", size: "sm", color: "primary" }),
          h(
            "Column",
            { gap: 0.5 },
            h("Title", { text: basename || p.filePath, size: "sm" }),
            given(subtitle) && h("Caption", { text: subtitle }),
          ),
        ),
        h("Badge", {
          label: hasChanges ? "Preview only (not applied)" : "No changes needed",
          color: hasChanges ? "info" : "success",
          variant: "soft",
        }),
      ),
      !hasChanges &&
        h("Alert", {
          title: "Already clean",
          message:
            "No using directive or formatting changes are needed for this file.",
          tone: "success",
        }),
      given(p.summary) && h("Text", { text: p.summary, size: "sm" }),
      given(p.diff) &&
        h("CodeBlock", {
          code: p.diff,
          language: "diff",
          filename: p.filePath,
        }),
    );
  },
});

export const CODE_ANALYZER_MACROS = [
  OperationProgress,
  McpErrorNotice,
  ProjectHealthCard,
  ComplexityHotspot,
  PackageDriftCard,
  SemanticQueryBuilder,
  DiffPreviewCard,
];

export const codeAnalyzerMacros = new MacroExpander(CODE_ANALYZER_MACROS);
export type { Value };
