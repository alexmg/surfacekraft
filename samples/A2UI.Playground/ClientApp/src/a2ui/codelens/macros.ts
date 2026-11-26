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
      if (/(fail|error|critical|untrusted)/.test(lower)) return "danger";
      if (/(warn|loading|running|indexing)/.test(lower)) return "warning";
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
    percent: z.number(),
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
        value: p.percent,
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

export const ProjectHealthCard = defineMacro({
  name: "ProjectHealthCard",
  description:
    "Project health summary wrapping the 7 get_project_health Roslyn dimensions (complexity hotspots, large classes, naming violations, unused symbols, reflection, async violations, disposable misuse). Macro: expands into standard components.",
  props: z.object({
    project: z.string(),
    status: z.string().optional(),
    tone: tone.optional(),
    complexityHotspots: z.number(),
    largeClasses: z.number(),
    namingViolations: z.number(),
    unusedSymbols: z.number(),
    reflectionUsages: z.number(),
    asyncViolations: z.number(),
    disposableMisuse: z.number(),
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
          { label: "Large classes", value: p.largeClasses },
          { label: "Unused symbols", value: p.unusedSymbols },
          { label: "Naming violations", value: p.namingViolations },
          { label: "Async violations", value: p.asyncViolations },
          { label: "Disposable misuse", value: p.disposableMisuse },
          { label: "Reflection usages", value: p.reflectionUsages },
        ],
      }),
      given(p.topHotspot) && h("Caption", { text: `Top hotspot: ${p.topHotspot}` }),
    );
  },
});

export const ComplexityHotspot = defineMacro({
  name: "ComplexityHotspot",
  description:
    "Method complexity hotspot card showing symbol signature, cyclomatic and cognitive complexity, nesting depth, file location, and refactoring guidance. Macro: expands into standard components.",
  props: z.object({
    symbol: z.string(),
    signature: z.string().optional(),
    project: z.string().optional(),
    file: z.string().optional(),
    line: z.number().optional(),
    cyclomatic: z.number(),
    cognitive: z.number().optional(),
    nestingDepth: z.number().optional(),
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
          ...(p.cognitive !== undefined
            ? [{ label: "Cognitive", value: p.cognitive }]
            : []),
          ...(p.nestingDepth !== undefined
            ? [{ label: "Nesting", value: p.nestingDepth }]
            : []),
        ],
      }),
      given(p.recommendation) && h("Caption", { text: p.recommendation }),
    );
  },
});

export const DiBindingCard = defineMacro({
  name: "DiBindingCard",
  description:
    "Dependency injection registration card showing service abstraction, concrete implementation, lifetime badge, project, and registration site. Macro: expands into standard components.",
  props: z.object({
    service: z.string(),
    implementation: z.string().optional(),
    lifetime: z.enum(["Singleton", "Scoped", "Transient", "Unknown"]),
    project: z.string().optional(),
    site: z.string().optional(),
    kind: z.string().optional(),
  }),
  expand: (p) =>
    h(
      "Card",
      { gap: 2.5 },
      h(
        "Row",
        { justify: "spaceBetween", align: "center", gap: 2 },
        h(
          "Row",
          { align: "center", gap: 2 },
          h("Icon", { name: "plug", size: "sm", color: "primary" }),
          h("Title", { text: p.service, size: "sm" }),
        ),
        h("Badge", {
          label: p.lifetime,
          color:
            p.lifetime === "Singleton"
              ? "info"
              : p.lifetime === "Scoped"
                ? "discovery"
                : p.lifetime === "Transient"
                  ? "success"
                  : "secondary",
          variant: "soft",
        }),
      ),
      given(p.implementation) &&
        h("Text", { text: `-> ${p.implementation}`, fontWeight: "medium" }),
      h("KeyValueList", {
        columns: 2,
        items: [
          ...(p.project ? [{ label: "Project", value: p.project }] : []),
          ...(p.site ? [{ label: "Site", value: p.site }] : []),
          ...(p.kind ? [{ label: "Kind", value: p.kind }] : []),
        ],
      }),
    ),
});

export const TestGapActionCard = defineMacro({
  name: "TestGapActionCard",
  description:
    "Uncovered high-risk symbol card with project, file location, complexity score, and action button to generate or inspect a test skeleton. Macro: expands into standard components.",
  props: z.object({
    symbol: z.string(),
    project: z.string().optional(),
    file: z.string().optional(),
    line: z.number().optional(),
    cyclomatic: z.number().optional(),
    summary: z.string().optional(),
    actionLabel: z.string().optional(),
  }),
  events: onAction(
    "Fires when generating or requesting a test skeleton for this uncovered symbol.",
  ),
  expand: (p) => {
    const loc =
      p.file && p.line ? `${p.file}:${p.line}` : p.file ? p.file : p.project;
    return h(
      "Card",
      { gap: 2.5 },
      h(
        "Row",
        { justify: "spaceBetween", align: "start", gap: 2 },
        h(
          "Row",
          { align: "center", gap: 2 },
          h("Icon", { name: "flask-conical", size: "sm", color: "warning" }),
          h(
            "Column",
            { gap: 0.5 },
            h("Title", { text: p.symbol, size: "sm" }),
            given(loc) && h("Caption", { text: loc }),
          ),
        ),
        h("Badge", {
          label:
            p.cyclomatic !== undefined ? `CC ${p.cyclomatic}` : "Uncovered",
          color: "warning",
          variant: "soft",
        }),
      ),
      given(p.summary) && h("Text", { text: p.summary, size: "sm" }),
      given(p.onAction) &&
        h(
          "Row",
          { justify: "end", align: "center" },
          h("Button", {
            label: p.actionLabel ?? "Generate test skeleton",
            icon: "sparkles",
            variant: "primary",
            size: "sm",
            onClick: p.onAction,
          }),
        ),
    );
  },
});

export const McpErrorNotice = defineMacro({
  name: "McpErrorNotice",
  description:
    "Structured recovery notice for Roslyn MCP analysis errors such as NoSolutionLoaded, SolutionNotTrusted, or SymbolNotFound. Macro: expands into standard components.",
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
        title: `${p.title} (${p.code})`,
        message: p.message,
        tone: p.code === "SolutionNotTrusted" ? "warning" : "error",
      }),
      given(p.solution || p.hint) &&
        h("KeyValueList", {
          items: [
            ...(p.solution ? [{ label: "Solution", value: p.solution }] : []),
            ...(p.hint ? [{ label: "Next step", value: p.hint }] : []),
          ],
        }),
      given(p.onAction) &&
        h(
          "Row",
          { justify: "end" },
          h("Button", {
            label: p.actionLabel ?? "Retry check",
            variant: "secondary",
            size: "sm",
            onClick: p.onAction,
          }),
        ),
    ),
});

export const CODELENS_MACROS = [
  OperationProgress,
  ProjectHealthCard,
  ComplexityHotspot,
  DiBindingCard,
  TestGapActionCard,
  McpErrorNotice,
];

export const codeLensMacros = new MacroExpander(CODELENS_MACROS);
export type { Value };
