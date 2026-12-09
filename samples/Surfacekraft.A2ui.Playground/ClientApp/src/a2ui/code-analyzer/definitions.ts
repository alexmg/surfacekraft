import { z } from "zod";
import { chartDefinitions } from "../catalog/definitions/charts";
import { contentDefinitions } from "../catalog/definitions/content";
import { dataDefinitions } from "../catalog/definitions/data";
import { feedbackDefinitions } from "../catalog/definitions/feedback";
import { graphDefinitions } from "../catalog/definitions/graphs";
import { inputDefinitions } from "../catalog/definitions/inputs";
import { layoutDefinitions } from "../catalog/definitions/layout";
import { def, onAction } from "../catalog/definitions/shared";

export const codeAnalyzerOwnDefinitions = {
  SymbolCard: def(
    "Domain",
    "Code symbol detail card showing name, fully qualified name, kind, project, file:line location, signature, modifiers, summary, key metrics, and optional inspect action (backed by find_code, get_symbol_info, get_type_info).",
    z.object({
      name: z.string(),
      fullName: z.string().optional(),
      kind: z
        .string()
        .describe(
          "Symbol kind: class, interface, record, struct, enum, method, property, field, delegate, or namespace.",
        ),
      project: z.string().optional(),
      file: z.string().optional(),
      line: z.number().optional(),
      signature: z.string().optional(),
      summary: z.string().optional(),
      visibility: z.string().optional(),
      modifiers: z.array(z.string()).optional(),
      metrics: z
        .array(
          z.object({
            label: z.string(),
            value: z.union([z.string(), z.number()]),
          }),
        )
        .optional(),
      actionLabel: z.string().optional(),
    }),
    onAction("Fires when the symbol inspect action button is clicked."),
  ),

  DependencyGraph: def(
    "Domain",
    "Project or symbol dependency explorer with layered nodes, edge kinds (direct, transitive, circular, nuget), interactive filtering, and circular cycle highlights (backed by get_project_graph and get_type_dependencies).",
    z.object({
      title: z.string().optional(),
      root: z.string().optional(),
      nodes: z.array(
        z.object({
          id: z.string(),
          label: z.string().optional(),
          kind: z.string().optional(),
          layer: z.number().optional(),
          metrics: z.string().optional(),
        }),
      ),
      edges: z.array(
        z.object({
          from: z.string(),
          to: z.string(),
          kind: z.enum(["direct", "transitive", "circular", "nuget"]).optional(),
          label: z.string().optional(),
        }),
      ),
      cycles: z.array(z.array(z.string())).optional(),
    }),
  ),

  DiagnosticList: def(
    "Domain",
    "Filterable compiler and analyzer diagnostic list showing severity, rule ID (CS/CA/IDE), message, project, file path, and line number (backed by get_diagnostics and diagnostic_hotspots).",
    z.object({
      title: z.string().optional(),
      items: z.array(
        z.object({
          id: z.string().optional(),
          severity: z.enum(["error", "warning", "info", "hidden"]),
          message: z.string(),
          project: z.string().optional(),
          file: z.string().optional(),
          line: z.number().optional(),
          category: z.string().optional(),
        }),
      ),
      filterable: z.boolean().optional(),
      pageSize: z.number().optional(),
    }),
  ),

  HierarchyTree: def(
    "Domain",
    "Type inheritance and implementation explorer showing base types, implemented interfaces, and derived types or implementations (backed by get_type_hierarchy, find_implementations, find_overrides).",
    z.object({
      title: z.string().optional(),
      symbol: z.string(),
      bases: z
        .array(
          z.object({
            name: z.string(),
            kind: z.string().optional(),
            project: z.string().optional(),
            file: z.string().optional(),
          }),
        )
        .optional(),
      interfaces: z
        .array(
          z.object({
            name: z.string(),
            project: z.string().optional(),
          }),
        )
        .optional(),
      derived: z
        .array(
          z.object({
            name: z.string(),
            kind: z.string().optional(),
            project: z.string().optional(),
            file: z.string().optional(),
            children: z
              .array(
                z.object({
                  name: z.string(),
                  kind: z.string().optional(),
                  project: z.string().optional(),
                }),
              )
              .optional(),
          }),
        )
        .optional(),
    }),
  ),

  ApiDiffList: def(
    "Domain",
    "Changed declarations and impact analysis list showing symbol, change classification (breaking, added, removed, changed, unchanged), signature, and detail (backed by changed_symbols and analyze_change_impact).",
    z.object({
      title: z.string().optional(),
      target: z.string().optional(),
      items: z.array(
        z.object({
          symbol: z.string(),
          change: z.enum(["breaking", "added", "removed", "changed", "unchanged"]),
          kind: z.string().optional(),
          detail: z.string().optional(),
          signature: z.string().optional(),
          project: z.string().optional(),
        }),
      ),
      actionLabel: z.string().optional(),
    }),
    onAction("Fires when the API diff action button is clicked."),
  ),
};

export const codeAnalyzerDefinitions = {
  ...layoutDefinitions,
  ...contentDefinitions,
  ...dataDefinitions,
  ...chartDefinitions,
  ...graphDefinitions,
  ...inputDefinitions,
  ...feedbackDefinitions,
  ...codeAnalyzerOwnDefinitions,
};

export type CodeAnalyzerDefinitions = typeof codeAnalyzerDefinitions;
export type CodeAnalyzerComponentName = keyof CodeAnalyzerDefinitions;
export type CodeAnalyzerOwnComponentName = keyof typeof codeAnalyzerOwnDefinitions;
