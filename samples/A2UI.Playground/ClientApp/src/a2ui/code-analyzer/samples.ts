import type { Sample, SampleComponent } from "../catalog/samples/types";
import type { CodeAnalyzerOwnComponentName } from "./definitions";
import { codeAnalyzerMacros } from "./macros";

export const codeAnalyzerComponentSamples: Record<
  CodeAnalyzerOwnComponentName,
  Sample
> = {
  SymbolCard: {
    components: [
      {
        id: "root",
        component: "SymbolCard",
        name: "A2uiChatClient",
        fullName: "A2UI.Extensions.AI.A2uiChatClient",
        kind: "class",
        project: "A2UI.Extensions.AI",
        file: "src/A2UI.Extensions.AI/A2uiChatClient.cs",
        line: 24,
        visibility: "public",
        modifiers: ["sealed", "partial"],
        signature:
          "public sealed class A2uiChatClient : DelegatingChatClient",
        summary:
          "Decorates an IChatClient to inject A2UI system prompts, parse streamed Express or DirectJson operations, validate schemas, and expand server macros.",
        metrics: [
          { label: "Methods", value: 11 },
          { label: "Cyclomatic max", value: 14 },
          { label: "Callers", value: 9 },
        ],
        actionLabel: "Inspect callers",
      },
    ],
  },

  DependencyGraph: {
    wide: true,
    components: [
      {
        id: "root",
        component: "DependencyGraph",
        title: "A2UI.NET Project Dependencies",
        root: "A2UI.Playground",
        nodes: [
          {
            id: "A2UI.Playground",
            label: "A2UI.Playground",
            kind: "App",
            layer: 0,
            metrics: "9 refs",
          },
          {
            id: "A2UI.Hosting.AGUI",
            label: "A2UI.Hosting.AGUI",
            kind: "Library",
            layer: 1,
            metrics: "AG-UI host",
          },
          {
            id: "A2UI.Hosting.CopilotKit",
            label: "A2UI.Hosting.CopilotKit",
            kind: "Library",
            layer: 1,
            metrics: "CopilotKit",
          },
          {
            id: "A2UI.Extensions.AI",
            label: "A2UI.Extensions.AI",
            kind: "Library",
            layer: 2,
            metrics: "IChatClient",
          },
          {
            id: "A2UI.AgentSdk",
            label: "A2UI.AgentSdk",
            kind: "Core",
            layer: 3,
            metrics: "0 cycles",
          },
        ],
        edges: [
          { from: "A2UI.Playground", to: "A2UI.Hosting.AGUI", kind: "direct" },
          {
            from: "A2UI.Playground",
            to: "A2UI.Hosting.CopilotKit",
            kind: "direct",
          },
          {
            from: "A2UI.Hosting.AGUI",
            to: "A2UI.Extensions.AI",
            kind: "direct",
          },
          {
            from: "A2UI.Extensions.AI",
            to: "A2UI.AgentSdk",
            kind: "direct",
          },
          {
            from: "A2UI.Playground",
            to: "A2UI.AgentSdk",
            kind: "transitive",
          },
        ],
        cycles: [],
      },
    ],
  },

  DiagnosticList: {
    wide: true,
    components: [
      {
        id: "root",
        component: "DiagnosticList",
        title: "Solution Analyzer Diagnostics",
        filterable: true,
        items: [
          {
            id: "CA1822",
            severity: "warning",
            message:
              "Member 'NormalizeCatalogAlias' does not access instance data and can be marked as static.",
            project: "A2UI.AgentSdk",
            file: "CatalogResolver.cs",
            line: 74,
            category: "Performance",
          },
          {
            id: "CS8602",
            severity: "error",
            message:
              "Dereference of a possibly null reference on 'activeWorkspace'.",
            project: "A2UI.Playground",
            file: "GliderMcpService.cs",
            line: 192,
            category: "Nullability",
          },
          {
            id: "IDE0059",
            severity: "info",
            message:
              "Unnecessary assignment of a value to 'fallbackFormat'.",
            project: "A2UI.Extensions.AI",
            file: "A2uiChatClient.cs",
            line: 318,
            category: "CodeStyle",
          },
        ],
      },
    ],
  },

  HierarchyTree: {
    components: [
      {
        id: "root",
        component: "HierarchyTree",
        title: "Surface Format Strategy Hierarchy",
        symbol: "IA2uiFormatFactory",
        bases: [
          {
            name: "object",
            kind: "class",
            project: "System.Private.CoreLib",
          },
        ],
        interfaces: [
          { name: "IA2uiFormatFactory", project: "A2UI.AgentSdk" },
        ],
        derived: [
          {
            name: "ExpressFormatFactory",
            kind: "class",
            project: "A2UI.AgentSdk",
            file: "src/A2UI.AgentSdk/ExpressFormatFactory.cs",
          },
          {
            name: "DirectJsonFormatFactory",
            kind: "class",
            project: "A2UI.AgentSdk",
            file: "src/A2UI.AgentSdk/DirectJsonFormatFactory.cs",
          },
        ],
      },
    ],
  },

  ApiDiffList: {
    wide: true,
    components: [
      {
        id: "root",
        component: "ApiDiffList",
        title: "A2UI.Hosting.AGUI Changed Symbols & Impact",
        target: "main -> worktree",
        items: [
          {
            symbol: "A2uiAguiAgentOptions.CatalogResolver",
            change: "added",
            kind: "property",
            signature:
              "Func<RunAgentInput?, A2uiCatalog?>? CatalogResolver { get; set; }",
            detail: "Allows resolving a catalog per incoming AG-UI request.",
            project: "A2UI.Hosting.AGUI",
          },
          {
            symbol: "A2uiAguiAgentOptions.ConfigureChatOptions",
            change: "added",
            kind: "property",
            signature:
              "Action<A2uiAguiRunContext, ChatOptions>? ConfigureChatOptions { get; set; }",
            detail: "Attaches per-run tools and chat options before streaming.",
            project: "A2UI.Hosting.AGUI",
          },
          {
            symbol: "IA2uiAguiRunObserver.OnToolCall",
            change: "changed",
            kind: "method",
            signature:
              "IEnumerable<AgentResponseUpdate> OnToolCall(A2uiAguiRunContext, FunctionCallContent)",
            detail:
              "Default interface member keeps existing observers source-compatible.",
            project: "A2UI.Hosting.AGUI",
          },
        ],
        actionLabel: "Analyze impact graph",
      },
    ],
  },
};

export const CODE_ANALYZER_MACRO_SAMPLES: Record<string, SampleComponent> = {
  OperationProgress: {
    id: "root",
    component: "OperationProgress",
    title: "Loading a2ui-agent-dotnet.slnx",
    subtitle: "D:\\alexmg\\a2ui-dotnet\\a2ui-agent-dotnet.slnx",
    status: "Loading",
    percent: 64,
    phase: "Opening Roslyn workspace",
    elapsed: "2.4s",
    details: [
      { label: "Target", value: "a2ui-agent-dotnet.slnx" },
      { label: "Projects", value: 14 },
    ],
    steps: [
      {
        title: "Scan manifest",
        status: "done",
        time: "0ms",
        description: "14 projects discovered",
      },
      {
        title: "Load MSBuild workspace",
        status: "current",
        description: "Compiling syntax trees",
      },
      {
        title: "Warm up compilations & watcher",
        status: "upcoming",
      },
    ],
  },

  McpErrorNotice: {
    id: "root",
    component: "McpErrorNotice",
    code: "NoSolutionLoaded",
    title: "No workspace loaded",
    message:
      "The code analysis MCP server has not loaded a .sln, .slnx, or .csproj workspace yet.",
    solution: "a2ui-agent-dotnet.slnx",
    hint: "Open the Workspace switcher popover and click Load or Reload to warm up Roslyn compilations.",
    actionLabel: "Retry check",
    onAction: { event: { name: "retry_check" } },
  },

  ProjectHealthCard: {
    id: "root",
    component: "ProjectHealthCard",
    project: "A2UI.AgentSdk",
    status: "Healthy",
    complexityHotspots: 2,
    maxComplexity: 15,
    unusedSymbols: 3,
    unusedParameters: 1,
    warningsCount: 2,
    errorsCount: 0,
    linesOfCode: 4820,
    packageDrift: 0,
    topHotspot: "A2uiExpressParser.ParseLine (CC 15)",
  },

  ComplexityHotspot: {
    id: "root",
    component: "ComplexityHotspot",
    symbol: "A2uiChatClient.StreamSingleAttemptAsync",
    signature:
      "private async IAsyncEnumerable<ChatResponseUpdate> StreamSingleAttemptAsync(...)",
    project: "A2UI.Extensions.AI",
    file: "src/A2UI.Extensions.AI/A2uiChatClient.cs",
    line: 214,
    cyclomatic: 18,
    linesOfCode: 142,
    methodCount: 1,
    severity: "high",
    recommendation:
      "Extract streamed tool-call forwarding and retry accumulation into focused helper methods.",
  },

  PackageDriftCard: {
    id: "root",
    component: "PackageDriftCard",
    packageId: "Microsoft.Extensions.AI",
    versions: ["9.5.0", "9.6.0"],
    projectCount: 4,
    recommendedVersion: "9.6.0",
    hasAuditFinding: false,
    auditSummary: "Align version references across sample and core test projects.",
    severity: "moderate",
    actionLabel: "Inspect package usages",
    onAction: {
      event: {
        name: "inspect_package_usages",
        context: { packageId: "Microsoft.Extensions.AI" },
      },
    },
  },

  SemanticQueryBuilder: {
    id: "root",
    component: "SemanticQueryBuilder",
    title: "Semantic query builder",
    description:
      "Filter workspace symbols by project, kind, modifiers, or missing parameter types.",
    projects: ["A2UI.AgentSdk", "A2UI.Extensions.AI", "A2UI.Playground"],
    basePath: "/query",
    actionName: "run_semantic_query",
    submitLabel: "Run semantic query",
  },

  DiffPreviewCard: {
    id: "root",
    component: "DiffPreviewCard",
    filePath: "samples/A2UI.Playground/CatalogService.cs",
    operation: "organize_usings",
    project: "A2UI.Playground",
    hasChanges: true,
    hunkCount: 1,
    summary: "Removed 2 unused System using directives.",
    diff: [
      "--- a/samples/A2UI.Playground/CatalogService.cs",
      "+++ b/samples/A2UI.Playground/CatalogService.cs",
      "@@ -1,6 +1,4 @@",
      "-using System.Diagnostics;",
      " using System.Text.Json;",
      " using System.Text.Json.Nodes;",
      "-using System.Text.RegularExpressions;",
      " using A2UI.AgentSdk;",
    ].join("\n"),
  },
};

export function expandCodeAnalyzerMacroSample(name: string): SampleComponent[] {
  const sample = CODE_ANALYZER_MACRO_SAMPLES[name];
  if (!sample) return [];
  return codeAnalyzerMacros.expandSync([sample]).components as SampleComponent[];
}
