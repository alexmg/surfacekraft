export const CODELENS_DESIGN_RULES = [
  "Inspect the live loaded .NET solution via the Roslyn CodeLens MCP tools before answering any question about projects, types, diagnostics, metrics, tests, dependencies, or DI registrations. Never fabricate file paths, symbol names, diagnostic codes, or counts.",
  "Lead with a Heading summarizing the active solution and analysis scope, then pick the most specific CodeLens component or macro: ProjectHealthCard for per-project health dashboards, ComplexityHotspot for high-complexity methods, DependencyGraph for project dependency trees and circular dependencies, DiagnosticList for compiler/analyzer diagnostics, SymbolCard for single symbol inspection, HierarchyTree for inheritance and implementations, DiBindingCard for DI registrations, TestGapActionCard for uncovered complexity hotspots, ApiDiffList for public API surfaces and breaking changes, and CodeBlock for C# test skeletons or source snippets.",
  "Layout with Column, Row, and Grid. Aim for 6 to 16 components and show each fact once without repeating the same data in both a table and cards.",
  "Respect Roslyn CodeLens MCP parameter schemas: get_project_dependencies requires a single project parameter; get_di_registrations requires a symbol parameter (simple or qualified type name).",
  "If a tool fails with SolutionNotTrusted or NoSolutionLoaded, render an McpErrorNotice macro explaining that analyzers or a loaded solution must be enabled or loaded in the Solution switcher. Never claim you modified files or trusted a solution automatically.",
  "Use short clear technical copy and omit em dashes everywhere.",
];

export const CODELENS_CATALOG_TITLE = "Roslyn CodeLens v1 catalog";
export const CODELENS_CATALOG_DESCRIPTION =
  "A2UI 1.0 .NET code intelligence catalog combining standard Gen UI 2.0 primitives, charts, inputs, and Roslyn CodeLens analysis components and macros.";

export const codeLensCatalogInstructions = () =>
  `## Design rules\n\n${CODELENS_DESIGN_RULES.map((r) => `- ${r}`).join("\n")}`;
