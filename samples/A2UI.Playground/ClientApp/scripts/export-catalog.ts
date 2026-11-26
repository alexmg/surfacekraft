/**
 * Writes the playground catalogs as A2UI 1.0 catalog documents with CopilotKit's
 * `exportA2UICatalog`:
 *
 *  - `src/a2ui/export/catalog.json`
 *  - `src/a2ui/export/inference-catalog.json`
 *  - `src/a2ui/export/codelens-catalog.json`
 *  - `src/a2ui/export/codelens-inference-catalog.json`
 *
 *   pnpm catalog:export     (runs before `dev` and `build`)
 */
import { mkdirSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import {
  createGenerativeUI,
  exportA2UICatalog,
  standardUI,
} from "@copilotkit/react-core/v2/generative-ui";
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
import { codeLensDefinitions } from "../src/a2ui/codelens/definitions";
import { CODELENS_CATALOG_ID } from "../src/a2ui/codelens/ids";
import {
  CODELENS_CATALOG_DESCRIPTION,
  CODELENS_CATALOG_TITLE,
  codeLensCatalogInstructions,
} from "../src/a2ui/codelens/instructions";
import { CODELENS_MACROS } from "../src/a2ui/codelens/macros";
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
  const headless = createGenerativeUI({
    id: params.id,
    extends: [standardUI],
    components: params.entries,
  });
  const catalog = exportA2UICatalog(headless, {
    title: params.title,
    description: params.description,
    instructions: params.instructions,
  });

  const macroUI = createGenerativeUI({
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
  const macroComponents = exportA2UICatalog(macroUI).components as Record<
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

const codeLensPair = buildCatalogPair({
  id: CODELENS_CATALOG_ID,
  title: CODELENS_CATALOG_TITLE,
  description: CODELENS_CATALOG_DESCRIPTION,
  instructions: codeLensCatalogInstructions(),
  ownNames: Object.keys(codeLensDefinitions),
  entries: entriesFromDefs(codeLensDefinitions as unknown as Record<string, { description: string; props: z.ZodObject<z.ZodRawShape>; events?: Record<string, unknown>; writable?: readonly string[] }>),
  macros: CODELENS_MACROS,
});

const dir = join(__dirname, "../src/a2ui/export");
mkdirSync(dir, { recursive: true });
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
  `codelens catalog: ${Object.keys(codeLensPair.catalog.components).length} components, ${Object.keys(codeLensPair.catalog.functions).length} functions -> ${write("codelens-catalog.json", codeLensPair.catalog)}`,
);
console.log(
  `codelens inference: + ${codeLensPair.macroCount} macros -> ${write("codelens-inference-catalog.json", codeLensPair.inference)}`,
);
