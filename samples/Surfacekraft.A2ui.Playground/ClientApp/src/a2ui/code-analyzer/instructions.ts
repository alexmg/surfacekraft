export const CODE_ANALYZER_DESIGN_RULES = [
  "Inspect the live loaded .NET workspace via the Code Analyzer MCP tools (Glider) before answering any question about projects, types, diagnostics, metrics, packages, Git changes, or refactoring diffs. Never fabricate file paths, symbol names, diagnostic codes, or counts.",
  "Respect the opaque symbolKey workflow: obtain symbolKey from find_code, semantic_query, get_structure, or get_symbol_at_position before calling get_symbol_info, get_source, find_references, find_callers, get_outgoing_calls, find_implementations, find_overrides, get_type_hierarchy, or analyze_change_impact.",
  "Lead with a Heading summarizing the active workspace and analysis scope, then pick the best Code Analyzer component or macro: ProjectHealthCard, ComplexityHotspot, PackageDriftCard, SemanticQueryBuilder, DiffPreviewCard, McpErrorNotice, DependencyGraph, GraphView, DiagnosticList, SymbolCard, HierarchyTree, ApiDiffList, Treemap, Heatmap, ScatterChart, BarChart, or StatGroup. Use DependencyGraph for layered project/package dependency cycles and GraphView for interactive call graphs, event flows, or architecture topologies.",
  "Layout with Column, Row, and Grid. Aim for 6 to 16 components and show each fact once without repeating the same data in both a table and cards.",
  "Use organize_usings and format_document only as read-only dry-run previews (applyChanges is forced to false on the server) and render results with DiffPreviewCard; never claim files were modified on disk.",
  "If a tool fails because no workspace is loaded or an operation times out, render an McpErrorNotice macro guiding the user to the Workspace switcher.",
  "Use short clear technical copy and omit em dashes everywhere.",
];

export const CODE_ANALYZER_CATALOG_TITLE = "Code Analyzer v1 catalog";
export const CODE_ANALYZER_CATALOG_DESCRIPTION =
  "A2UI 1.0 .NET static analysis catalog combining Gen UI 2.0 primitives, charts, inputs, and Code Analyzer components and macros powered by Glider Roslyn MCP.";

export const codeAnalyzerCatalogInstructions = () =>
  `## Design rules\n\n${CODE_ANALYZER_DESIGN_RULES.map((r) => `- ${r}`).join("\n")}`;
