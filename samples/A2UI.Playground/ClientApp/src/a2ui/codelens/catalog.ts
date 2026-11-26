"use client";

import type { ComponentType } from "react";
import {
  createGenerativeUI,
  standardUI,
} from "@copilotkit/react-core/v2/generative-ui";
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
  codeLensDefinitions,
  type CodeLensComponentName,
} from "./definitions";
import { CODELENS_CATALOG_ID } from "./ids";
import { codeLensRenderers } from "./renderers";

type OwnEntry = {
  component: ComponentType<never>;
  description: string;
  props: z.ZodObject<z.ZodRawShape>;
  events?: Record<string, { description?: string; parameters?: z.ZodTypeAny }>;
  writable?: readonly string[];
};

const own = Object.fromEntries(
  (Object.keys(codeLensDefinitions) as CodeLensComponentName[]).map((name) => {
    const d = codeLensDefinitions[name];
    return [
      name,
      {
        component: node(
          name,
          codeLensRenderers[name] as unknown as AnyRender,
        ) as unknown as ComponentType<never>,
        description: d.description,
        props: d.props as unknown as z.ZodObject<z.ZodRawShape>,
        ...("events" in d && d.events ? { events: d.events } : {}),
        ...("writable" in d && d.writable ? { writable: d.writable } : {}),
      } satisfies OwnEntry,
    ];
  }),
) as Record<CodeLensComponentName, OwnEntry>;

export const codeLensUI = createGenerativeUI({
  id: CODELENS_CATALOG_ID,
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
