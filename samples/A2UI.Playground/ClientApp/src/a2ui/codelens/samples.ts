import type { Sample, SampleComponent } from "../catalog/samples/types";
import type { CodeLensOwnComponentName } from "./definitions";
import { codeLensMacros } from "./macros";

export const codeLensComponentSamples: Record<CodeLensOwnComponentName, Sample> = {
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
              "Dereference of a possibly null reference on 'activeSolution'.",
            project: "A2UI.Playground",
            file: "RoslynCodeLensMcpService.cs",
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
        title: "A2UI.Hosting.AGUI Public API Changes",
        target: "main -> feature/codelens",
        items: [
          {
            symbol: "A2uiAguiAgentOptions.CatalogResolver",
            change: "added",
            kind: "property",
            signature: "Func<RunAgentInput?, A2uiCatalog?>? CatalogResolver { get; set; }",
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
            detail: "Default interface member keeps existing observers source-compatible.",
            project: "A2UI.Hosting.AGUI",
          },
        ],
        actionLabel: "Review compatibility report",
      },
    ],
  },
};

export const CODELENS_MACRO_SAMPLES: Record<string, SampleComponent> = {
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
        title: "Check analyzer trust",
        status: "upcoming",
      },
    ],
  },

  ProjectHealthCard: {
    id: "root",
    component: "ProjectHealthCard",
    project: "A2UI.AgentSdk",
    status: "Healthy",
    complexityHotspots: 2,
    largeClasses: 1,
    namingViolations: 0,
    unusedSymbols: 3,
    reflectionUsages: 1,
    asyncViolations: 0,
    disposableMisuse: 0,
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
    cognitive: 24,
    nestingDepth: 4,
    severity: "high",
    recommendation:
      "Extract streamed tool-call forwarding and retry accumulation into focused helper methods.",
  },

  DiBindingCard: {
    id: "root",
    component: "DiBindingCard",
    service: "IRoslynCodeLensService",
    implementation: "RoslynCodeLensMcpService",
    lifetime: "Singleton",
    project: "A2UI.Playground",
    site: "Program.cs:46",
    kind: "AddHostedService + Interface",
  },

  TestGapActionCard: {
    id: "root",
    component: "TestGapActionCard",
    symbol: "CatalogService.ResolveProfileFromOps",
    project: "A2UI.Playground",
    file: "CatalogService.cs",
    line: 152,
    cyclomatic: 7,
    summary:
      "Public catalog negotiation method with multiple fallback branches has 0 direct unit test callers.",
    actionLabel: "Generate test skeleton",
    onAction: { event: "generate_test_skeleton", context: { symbol: "CatalogService.ResolveProfileFromOps" } },
  },

  McpErrorNotice: {
    id: "root",
    component: "McpErrorNotice",
    code: "SolutionNotTrusted",
    title: "Analyzers require trust confirmation",
    message:
      "Analyzer execution is disabled for newly loaded external solutions until explicitly approved in the Solution Switcher.",
    solution: "ExternalSample.sln",
    hint: "Open the Solution popover and click Trust analyzers to enable get_diagnostics.",
    actionLabel: "Retry check",
    onAction: { event: "retry_check" },
  },
};

export function expandCodeLensMacroSample(name: string): SampleComponent[] {
  const sample = CODELENS_MACRO_SAMPLES[name];
  if (!sample) return [];
  return codeLensMacros.expandSync([sample]).components as SampleComponent[];
}
