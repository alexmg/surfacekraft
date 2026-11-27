"use client";

import type { ComponentType } from "react";
import { createA2uiCatalog } from "@/lib/a2ui-engine";
import { standardUI } from "@/a2ui/standard";
import type { z } from "zod";
import {
  BLUEPRINT,
  blueprintSchema,
  markedStandard,
  node,
} from "../catalog/catalog";
import type { AnyRender } from "../catalog/catalog";
import { BlueprintFrame } from "../catalog/renderers/blueprint";
import {
  codeAnalyzerDefinitions,
  type CodeAnalyzerComponentName,
} from "./definitions";
import { CODE_ANALYZER_CATALOG_ID } from "./ids";
import { codeAnalyzerRenderers } from "./renderers";

type OwnEntry = {
  component: ComponentType<never>;
  description: string;
  props: z.ZodObject<z.ZodRawShape>;
  events?: Record<string, { description?: string; parameters?: z.ZodTypeAny }>;
  writable?: readonly string[];
};

const own = Object.fromEntries(
  (Object.keys(codeAnalyzerDefinitions) as CodeAnalyzerComponentName[]).map(
    (name) => {
      const d = codeAnalyzerDefinitions[name];
      return [
        name,
        {
          component: node(
            name,
            codeAnalyzerRenderers[name] as unknown as AnyRender,
          ) as unknown as ComponentType<never>,
          description: d.description,
          props: d.props as unknown as z.ZodObject<z.ZodRawShape>,
          ...("events" in d && d.events ? { events: d.events } : {}),
          ...("writable" in d && d.writable ? { writable: d.writable } : {}),
        } satisfies OwnEntry,
      ];
    },
  ),
) as Record<CodeAnalyzerComponentName, OwnEntry>;

export const codeAnalyzerUI = createA2uiCatalog({
  id: CODE_ANALYZER_CATALOG_ID,
  extends: [standardUI],
  overrides: markedStandard as never,
  components: {
    ...own,
    [BLUEPRINT]: {
      component: node(
        BLUEPRINT,
        BlueprintFrame as unknown as AnyRender,
      ) as unknown as ComponentType<never>,
      props: blueprintSchema,
    },
  },
});
