"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import { CopilotKitProvider } from "@copilotkit/react-core/v2";
import type { GenerativeUIConfig } from "@copilotkit/react-core/v2/generative-ui";
import { playgroundUI } from "@/a2ui/catalog/catalog";
import { CATALOG_ID } from "@/a2ui/catalog/ids";
import { codeLensUI } from "@/a2ui/codelens/catalog";
import { CODELENS_CATALOG_ID } from "@/a2ui/codelens/ids";
import { useDesignSystem } from "@/design-systems/context";
import { DESIGN_SYSTEM_THEMES } from "@/design-systems/themes";
import type { Format, ModelChoice, ModelId } from "@/lib/model-options";
import { runStore } from "@/lib/run-store";
import { forgetChat } from "./agent-tap";
import { surfaceRenderer } from "./surface-renderer";

export type Mode = "compose" | "dynamic" | "auto";
export type CatalogChoiceId = "playground" | "roslyn-codelens";

export const CATALOG_CHOICES: Array<{
  id: CatalogChoiceId;
  uri: string;
  label: string;
  shortLabel: string;
  hint: string;
}> = [
  {
    id: "playground",
    uri: CATALOG_ID,
    label: "Playground v1.0",
    shortLabel: "Playground",
    hint: "Charts, maps, forms, consumer cards and macros",
  },
  {
    id: "roslyn-codelens",
    uri: CODELENS_CATALOG_ID,
    label: "Roslyn CodeLens v1",
    shortLabel: "CodeLens",
    hint: ".NET static analysis tools, solution switching and diagnostics",
  },
];

export function catalogUriFor(id: CatalogChoiceId): string {
  return id === "roslyn-codelens" ? CODELENS_CATALOG_ID : CATALOG_ID;
}

type Settings = {
  mode: Mode;
  setMode: (m: Mode) => void;
  model: ModelId;
  setModel: (m: ModelId) => void;
  format: Format;
  setFormat: (f: Format) => void;
  catalogId: CatalogChoiceId;
  setCatalogId: (c: CatalogChoiceId) => void;
  activeCatalogUri: string;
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
  catalogId: "playground",
  setCatalogId: () => {},
  activeCatalogUri: CATALOG_ID,
  models: [],
});
/** The run settings: composition mode, configured model, A2UI format, and active catalog. */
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
const CATALOG_SESSION_KEY = "a2ui-catalog";

let catalogReloadChecked = false;
function resetCatalogOnReload() {
  if (catalogReloadChecked) return;
  catalogReloadChecked = true;
  try {
    const [nav] = performance.getEntriesByType(
      "navigation",
    ) as PerformanceNavigationTiming[];
    if (nav?.type === "reload") sessionStorage.removeItem(CATALOG_SESSION_KEY);
  } catch {}
}

/**
 * Model and format kept across visits (`localStorage`), plus the active catalog
 * defaulting to `UI Playground` on every fresh visit or reload.
 */
function useStoredChoice() {
  const [model, setModelState] = useState<ModelId>("");
  const [format, setFormatState] = useState<Format>("express");
  const [catalogId, setCatalogIdState] =
    useState<CatalogChoiceId>("playground");
  const latestRef = useRef<{
    model: ModelId;
    format: Format;
    catalogId: CatalogChoiceId;
  }>({ model: "", format: "express", catalogId: "playground" });
  latestRef.current = { model, format, catalogId };

  useEffect(() => {
    try {
      const saved = JSON.parse(localStorage.getItem(SETTINGS_KEY) ?? "{}") as {
        model?: ModelId;
        format?: Format;
        catalogId?: unknown;
      };
      if (typeof saved.model === "string" && saved.model.length > 0)
        setModelState(saved.model);
      if (saved.format === "json" || saved.format === "express")
        setFormatState(saved.format);
      // Clear any legacy catalogId persisted by earlier builds so UI Playground stays the default on open.
      if ("catalogId" in saved) {
        delete saved.catalogId;
        localStorage.setItem(SETTINGS_KEY, JSON.stringify(saved));
      }
    } catch {}

    resetCatalogOnReload();
    try {
      const sessionCatalog = sessionStorage.getItem(CATALOG_SESSION_KEY);
      if (sessionCatalog === "roslyn-codelens") {
        setCatalogIdState("roslyn-codelens");
      }
    } catch {}
  }, []);

  const saveSettings = useCallback(
    (next: { model?: ModelId; format?: Format }) => {
      try {
        localStorage.setItem(
          SETTINGS_KEY,
          JSON.stringify({
            model: latestRef.current.model,
            format: latestRef.current.format,
            ...next,
          }),
        );
      } catch {}
    },
    [],
  );

  const setModel = useCallback(
    (m: ModelId) => {
      setModelState(m);
      saveSettings({ model: m });
    },
    [saveSettings],
  );

  const setFormat = useCallback(
    (f: Format) => {
      setFormatState(f);
      saveSettings({ format: f });
    },
    [saveSettings],
  );

  const setCatalogId = useCallback((c: CatalogChoiceId) => {
    if (c === latestRef.current.catalogId) return;
    setCatalogIdState(c);
    try {
      if (c === "playground") sessionStorage.removeItem(CATALOG_SESSION_KEY);
      else sessionStorage.setItem(CATALOG_SESSION_KEY, c);
    } catch {}
    // Prevent surfaces from an incompatible catalog replaying into the newly keyed provider.
    runStore.reset();
    forgetChat();
  }, []);

  return {
    model,
    format,
    catalogId,
    setModelForNow: setModelState,
    setModel,
    setFormat,
    setCatalogId,
  };
}

const RENDERERS = [surfaceRenderer];

/**
 * Gen UI 2.0 with the tool transport: the browser sends the catalog to the
 * agent in the generative UI envelope, the agent streams A2UI 1.0
 * `generative-ui-surface` activities back, and CopilotKit renders them.
 */
function useGenerativeUIConfig(catalogId: CatalogChoiceId): GenerativeUIConfig {
  const { id } = useDesignSystem();
  const ui = catalogId === "roslyn-codelens" ? codeLensUI : playgroundUI;
  return useMemo(
    () => ({
      ui,
      theme: DESIGN_SYSTEM_THEMES[id],
      transport: "tool",
    }),
    [ui, id],
  );
}

export function Providers({ children }: { children: React.ReactNode }) {
  const [mode, setMode] = useState<Mode>("compose");
  const {
    model,
    setModel,
    format,
    setFormat,
    catalogId,
    setCatalogId,
    setModelForNow,
  } = useStoredChoice();
  const activeCatalogUri = catalogUriFor(catalogId);
  const generativeUI = useGenerativeUIConfig(catalogId);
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
      __a2uiCatalogId?: CatalogChoiceId;
      __a2uiCatalogUri?: string;
      __setFormat?: (f: Format) => void;
      __setModel?: (m: ModelId) => void;
      __setCatalogId?: (c: CatalogChoiceId) => void;
    };
    w.__setMode = setMode;
    w.__setFormat = setFormat;
    w.__setModel = setModel;
    w.__setCatalogId = setCatalogId;
    w.__a2uiMode = mode;
    w.__a2uiModel = model;
    w.__a2uiFormat = format;
    w.__a2uiCatalogId = catalogId;
    w.__a2uiCatalogUri = activeCatalogUri;
  }, [
    mode,
    model,
    format,
    catalogId,
    activeCatalogUri,
    setFormat,
    setModel,
    setCatalogId,
  ]);
  // `properties` reach the agent as `forwardedProps`.
  const properties = useMemo(
    () => ({ mode, model, format, catalogId: activeCatalogUri }),
    [mode, model, format, activeCatalogUri],
  );
  return (
    <ModeContext.Provider
      value={{
        mode,
        setMode,
        model,
        setModel,
        format,
        setFormat,
        catalogId,
        setCatalogId,
        activeCatalogUri,
        models,
      }}
    >
      <CopilotKitProvider
        key={catalogId}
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
