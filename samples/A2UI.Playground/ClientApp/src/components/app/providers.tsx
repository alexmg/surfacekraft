"use client";

import { createContext, useContext, useEffect, useMemo, useState } from "react";
import { CopilotKitProvider } from "@copilotkit/react-core/v2";
import type { GenerativeUIConfig } from "@copilotkit/react-core/v2/generative-ui";
import { playgroundUI } from "@/a2ui/catalog/catalog";
import { useDesignSystem } from "@/design-systems/context";
import { DESIGN_SYSTEM_THEMES } from "@/design-systems/themes";
import type { Format, ModelChoice, ModelId } from "@/lib/model-options";
import { surfaceRenderer } from "./surface-renderer";

export type Mode = "compose" | "dynamic" | "auto";

type Settings = {
  mode: Mode;
  setMode: (m: Mode) => void;
  model: ModelId;
  setModel: (m: ModelId) => void;
  format: Format;
  setFormat: (f: Format) => void;
  /** Models discovered from the .NET server (`GET /api/models`). */
  models: ModelChoice[];
};

const ModeContext = createContext<Settings>({
  mode: "compose",
  setMode: () => {},
  model: "",
  setModel: () => {},
  format: "express",
  setFormat: () => {},
  models: [],
});
/** The run settings: composition mode, configured model, and A2UI format (Express vs JSON). */
export const useMode = () => useContext(ModeContext);

/** Which models can run on the .NET backend (`GET /api/models`). */
function useModelChoices() {
  const [state, setState] = useState<{
    defaultModel: ModelId | null;
    models: ModelChoice[];
  }>({ defaultModel: null, models: [] });
  useEffect(() => {
    let live = true;
    fetch("/api/models", { cache: "no-store" })
      .then((r) => (r.ok ? r.json() : null))
      .then(
        (
          body: {
            defaultModel?: string;
            models?: Array<Partial<ModelChoice> & { id: string }>;
          } | null,
        ) => {
          if (!live || !Array.isArray(body?.models)) return;
          const normalized: ModelChoice[] = body.models
            .filter((m) => typeof m?.id === "string" && m.id.length > 0)
            .map((m) => ({
              id: m.id,
              label: m.label ?? m.id,
              note: m.note ?? "",
              available: Boolean(m.available),
              reason: m.reason ?? null,
            }));
          setState({
            defaultModel: body.defaultModel ?? normalized[0]?.id ?? null,
            models: normalized,
          });
        },
      )
      .catch(() => {});
    return () => {
      live = false;
    };
  }, []);
  return state;
}

const SETTINGS_KEY = "a2ui-run-settings";

/** Model and format, kept for this viewer across visits. */
function useStoredChoice() {
  const [model, setModelState] = useState<ModelId>("");
  const [format, setFormatState] = useState<Format>("express");
  useEffect(() => {
    try {
      const saved = JSON.parse(localStorage.getItem(SETTINGS_KEY) ?? "{}") as {
        model?: ModelId;
        format?: Format;
      };
      if (typeof saved.model === "string" && saved.model.length > 0)
        setModelState(saved.model);
      if (saved.format === "json" || saved.format === "express")
        setFormatState(saved.format);
    } catch {}
  }, []);
  const save = (next: { model?: ModelId; format?: Format }) => {
    try {
      localStorage.setItem(
        SETTINGS_KEY,
        JSON.stringify({ model, format, ...next }),
      );
    } catch {}
  };
  return {
    model,
    format,
    setModelForNow: setModelState,
    setModel: (m: ModelId) => {
      setModelState(m);
      save({ model: m });
    },
    setFormat: (f: Format) => {
      setFormatState(f);
      save({ format: f });
    },
  };
}

const RENDERERS = [surfaceRenderer];

/**
 * Gen UI 2.0 with the tool transport: the browser sends the catalog to the
 * agent in the generative UI envelope, the agent streams A2UI 1.0
 * `generative-ui-surface` activities back, and CopilotKit renders them.
 * The catalog never changes with the design system, only the theme does
 * (and the components, through `src/design-systems/overrides.ts`), so the
 * surfaces on the page repaint instead of starting over.
 */
function useGenerativeUIConfig(): GenerativeUIConfig {
  const { id } = useDesignSystem();
  return useMemo(
    () => ({
      ui: playgroundUI,
      theme: DESIGN_SYSTEM_THEMES[id],
      transport: "tool",
    }),
    [id],
  );
}

export function Providers({ children }: { children: React.ReactNode }) {
  const generativeUI = useGenerativeUIConfig();
  const [mode, setMode] = useState<Mode>("compose");
  const { model, setModel, format, setFormat, setModelForNow } =
    useStoredChoice();
  const { defaultModel, models } = useModelChoices();
  // Select the server's default or first available model when no valid stored model matches.
  useEffect(() => {
    if (!models.length) return;
    const current = models.find((m) => m.id === model);
    if (current?.available) return;
    const next =
      (defaultModel ? models.find((m) => m.id === defaultModel && m.available) : undefined) ??
      models.find((m) => m.available) ??
      models.find((m) => m.id === defaultModel) ??
      models[0];
    if (next && next.id !== model) setModelForNow(next.id);
  }, [models, defaultModel, model, setModelForNow]);
  useEffect(() => {
    const w = window as unknown as {
      __setMode?: (m: Mode) => void;
      __a2uiMode?: Mode;
      __a2uiModel?: ModelId;
      __a2uiFormat?: Format;
      __setFormat?: (f: Format) => void;
      __setModel?: (m: ModelId) => void;
    };
    w.__setMode = setMode;
    w.__setFormat = setFormat;
    w.__setModel = setModel;
    w.__a2uiMode = mode;
    w.__a2uiModel = model;
    w.__a2uiFormat = format;
  }, [mode, model, format, setFormat, setModel]);
  // `properties` reach the agent as `forwardedProps`.
  const properties = useMemo(
    () => ({ mode, model, format }),
    [mode, model, format],
  );
  return (
    <ModeContext.Provider
      value={{ mode, setMode, model, setModel, format, setFormat, models }}
    >
      <CopilotKitProvider
        runtimeUrl="/api/copilotkit"
        properties={properties}
        generativeUI={generativeUI}
        renderActivityMessages={RENDERERS}
        enableInspector={false}
      >
        {children}
      </CopilotKitProvider>
    </ModeContext.Provider>
  );
}
