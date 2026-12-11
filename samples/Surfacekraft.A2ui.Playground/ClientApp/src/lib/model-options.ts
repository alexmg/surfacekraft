/**
 * Models and formats offered by the playground. Models are discovered from the
 * .NET backend via `GET /api/models` rather than hardcoded on the client.
 */
export type ModelId = string;
export type Format = "express" | "json";
export type OpenAiApiMode = "chat" | "responses";
export type ModelProviderOrigin = "env" | "seeded" | "user";
export type ValidationMode = "repair" | "strict";

/** Friendly display names for recorded /watch replays that predate live backend discovery. */
const LEGACY_MODEL_LABELS: Record<string, string> = {
  gemini: "Gemini Flash",
  gemma: "Gemma 4",
  gpt: "GPT",
};

export const FORMAT_OPTIONS: Array<{
  id: Format;
  label: string;
  hint: string;
}> = [
  {
    id: "express",
    label: "Express",
    hint: "A2UI Express: one line per component, compiled by Surfacekraft.A2ui.AgentSdk on .NET",
  },
  {
    id: "json",
    label: "JSON",
    hint: "A2UI JSON: direct A2UI 1.0 operations emitted in <a2ui-json>",
  },
];

export const VALIDATION_MODE_OPTIONS: Array<{
  id: ValidationMode;
  label: string;
  shortLabel: string;
  hint: string;
}> = [
  {
    id: "repair",
    label: "Repair & fallback",
    shortLabel: "Repair",
    hint: "Retries failed compiles (up to 1) and falls back from Express to DirectJson when needed",
  },
  {
    id: "strict",
    label: "Strict validation",
    shortLabel: "Strict",
    hint: "Fails immediately on the first compile or validation error (0 retries, no JSON fallback)",
  },
];

/** One model as the picker shows it, returned by `GET /api/models`. */
export type ModelChoice = {
  id: ModelId;
  label: string;
  note: string;
  available: boolean;
  reason?: string | null;
  providerId?: string | null;
  model?: string | null;
  apiMode?: OpenAiApiMode | null;
  origin?: ModelProviderOrigin | null;
  isDefault?: boolean;
};

export const modelLabel = (
  id: string | null | undefined,
  models?: ReadonlyArray<Pick<ModelChoice, "id" | "label">>,
) => {
  if (!id) return "";
  return (
    models?.find((m) => m.id === id)?.label ??
    LEGACY_MODEL_LABELS[id] ??
    id
  );
};
