import { z } from "zod";

export const INTELLIGENT_UI_ACTIVITY_TYPE = "open-generative-ui";

export const IntelligentUiHostFunctionMetaSchema = z.object({
  name: z.string(),
  description: z.string().optional(),
  readOnlyHint: z.boolean().optional(),
  destructiveHint: z.boolean().optional(),
});

export const IntelligentUiContentSchema = z.object({
  title: z.string().optional(),
  summary: z.string().optional(),
  libraries: z.array(z.string()).optional(),
  initialHeight: z.number().optional(),
  placeholderMessages: z.array(z.string()).optional(),
  generating: z.boolean().optional(),
  css: z.string().optional(),
  cssComplete: z.boolean().optional(),
  html: z.array(z.string()).optional(),
  htmlComplete: z.boolean().optional(),
  jsFunctions: z.string().optional(),
  jsFunctionsComplete: z.boolean().optional(),
  jsExpressions: z.array(z.string()).optional(),
  jsExpressionsComplete: z.boolean().optional(),
  csp: z.string().optional(),
  importMap: z.object({ imports: z.record(z.string(), z.string()) }).optional(),
  sandboxEndpointPrefix: z.string().optional(),
  hostFunctions: z.array(IntelligentUiHostFunctionMetaSchema).optional(),
});

export type IntelligentUiContent = z.infer<typeof IntelligentUiContentSchema>;
