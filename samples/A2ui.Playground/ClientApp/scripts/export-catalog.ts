/**
 * Writes the playground catalogs as A2UI 1.0 catalog documents using `exportA2uiCatalog`:
 *
 *  - `src/a2ui/export/catalog.json`
 *  - `src/a2ui/export/inference-catalog.json`
 *  - `src/a2ui/export/code-analyzer-catalog.json`
 *  - `src/a2ui/export/code-analyzer-inference-catalog.json`
 *
 *   pnpm catalog:export     (runs before `dev` and `build`)
 */
import { mkdirSync, rmSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import {
  createA2uiCatalog,
  exportA2uiCatalog,
} from "../src/lib/a2ui-engine/schema";
import { createStandardManifestCatalog } from "../src/a2ui/standard/meta";
import type { ComponentType } from "react";
import type { z } from "zod";
import { definitions } from "../src/a2ui/catalog/definitions";
import { ownEntries } from "../src/a2ui/catalog/entries";
import { CATALOG_ID } from "../src/a2ui/catalog/ids";
import {
  CATALOG_DESCRIPTION,
  CATALOG_TITLE,
  catalogInstructions,
} from "../src/a2ui/catalog/instructions";
import { firstSentence, STYLE_PROPS } from "../src/a2ui/catalog/prompt-trim";
import { codeAnalyzerDefinitions } from "../src/a2ui/code-analyzer/definitions";
import { CODE_ANALYZER_CATALOG_ID } from "../src/a2ui/code-analyzer/ids";
import {
  CODE_ANALYZER_CATALOG_DESCRIPTION,
  CODE_ANALYZER_CATALOG_TITLE,
  codeAnalyzerCatalogInstructions,
} from "../src/a2ui/code-analyzer/instructions";
import { CODE_ANALYZER_MACROS } from "../src/a2ui/code-analyzer/macros";
import type { MacroDefinition } from "../src/a2ui/macros/macro";
import { MACROS } from "../src/a2ui/macros/macros";

type Schema = Record<string, unknown>;
type Entries = Record<
  string,
  { component: ComponentType<never>; props: z.ZodObject<z.ZodRawShape> }
>;
const Stub: ComponentType = () => null;

function entriesFromDefs(defs: Record<string, { description: string; props: z.ZodObject<z.ZodRawShape>; events?: Record<string, unknown>; writable?: readonly string[] }>): Entries {
  return Object.fromEntries(
    Object.entries(defs).map(([name, d]) => [
      name,
      {
        component: Stub,
        description: d.description,
        props: d.props,
        ...(d.events ? { events: d.events } : {}),
        ...(d.writable ? { writable: d.writable } : {}),
      },
    ]),
  ) as unknown as Entries;
}

function buildCatalogPair(params: {
  id: string;
  title: string;
  description: string;
  instructions: string;
  ownNames: string[];
  entries: Entries;
  macros: MacroDefinition[];
}) {
  const standardUI = createStandardManifestCatalog();
  const headless = createA2uiCatalog({
    id: params.id,
    extends: [standardUI],
    components: params.entries,
  });
  const catalog = exportA2uiCatalog(headless, {
    title: params.title,
    description: params.description,
    instructions: params.instructions,
  });

  const macroUI = createA2uiCatalog({
    id: `${params.id}/macros`,
    components: Object.fromEntries(
      params.macros.map((m) => [
        m.name,
        {
          component: Stub,
          description: m.description,
          props: m.props,
          ...(m.events ? { events: m.events } : {}),
        },
      ]),
    ) as unknown as Entries,
  });
  const macroComponents = exportA2uiCatalog(macroUI).components as Record<
    string,
    Schema
  >;

  const own = new Set(params.ownNames);
  const trimmed = Object.fromEntries(
    Object.entries(catalog.components as Record<string, Schema>).map(
      ([name, schema]) => {
        if (own.has(name)) return [name, schema];
        const required = new Set((schema.required as string[]) ?? []);
        const properties = Object.fromEntries(
          Object.entries(schema.properties as Record<string, Schema>).filter(
            ([k]) => required.has(k) || !STYLE_PROPS.has(k),
          ),
        );
        const description =
          typeof schema.description === "string"
            ? firstSentence(schema.description)
            : undefined;
        return [
          name,
          { ...schema, ...(description ? { description } : {}), properties },
        ];
      },
    ),
  );
  for (const name of Object.keys(macroComponents)) {
    if (trimmed[name]) {
      throw new Error(`Macro ${name} has the name of a catalog component`);
    }
  }
  const inferenceComponents = { ...trimmed, ...macroComponents };
  const inference = {
    ...catalog,
    components: inferenceComponents,
    $defs: {
      ...catalog.$defs,
      anyComponent: {
        oneOf: Object.keys(inferenceComponents).map((n) => ({
          $ref: `#/components/${n}`,
        })),
        discriminator: { propertyName: "component" },
      },
    },
  };

  return { catalog, inference, macroCount: Object.keys(macroComponents).length };
}

const playgroundPair = buildCatalogPair({
  id: CATALOG_ID,
  title: CATALOG_TITLE,
  description: CATALOG_DESCRIPTION,
  instructions: catalogInstructions(),
  ownNames: Object.keys(definitions),
  entries: ownEntries(() => Stub) as unknown as Entries,
  macros: MACROS,
});

const codeAnalyzerPair = buildCatalogPair({
  id: CODE_ANALYZER_CATALOG_ID,
  title: CODE_ANALYZER_CATALOG_TITLE,
  description: CODE_ANALYZER_CATALOG_DESCRIPTION,
  instructions: codeAnalyzerCatalogInstructions(),
  ownNames: Object.keys(codeAnalyzerDefinitions),
  entries: entriesFromDefs(codeAnalyzerDefinitions as unknown as Record<string, { description: string; props: z.ZodObject<z.ZodRawShape>; events?: Record<string, unknown>; writable?: readonly string[] }>),
  macros: CODE_ANALYZER_MACROS,
});

const dir = join(__dirname, "../src/a2ui/export");
mkdirSync(dir, { recursive: true });
for (const legacy of ["codelens-catalog.json", "codelens-inference-catalog.json"]) {
  rmSync(join(dir, legacy), { force: true });
}
const write = (file: string, value: unknown) => {
  const out = join(dir, file);
  mkdirSync(dirname(out), { recursive: true });
  writeFileSync(out, `${JSON.stringify(value, null, 1)}\n`);
  return out.replace(`${process.cwd()}/`, "");
};

console.log(
  `playground catalog: ${Object.keys(playgroundPair.catalog.components).length} components, ${Object.keys(playgroundPair.catalog.functions).length} functions -> ${write("catalog.json", playgroundPair.catalog)}`,
);
console.log(
  `playground inference: + ${playgroundPair.macroCount} macros -> ${write("inference-catalog.json", playgroundPair.inference)}`,
);
console.log(
  `code-analyzer catalog: ${Object.keys(codeAnalyzerPair.catalog.components).length} components, ${Object.keys(codeAnalyzerPair.catalog.functions).length} functions -> ${write("code-analyzer-catalog.json", codeAnalyzerPair.catalog)}`,
);
console.log(
  `code-analyzer inference: + ${codeAnalyzerPair.macroCount} macros -> ${write("code-analyzer-inference-catalog.json", codeAnalyzerPair.inference)}`,
);
