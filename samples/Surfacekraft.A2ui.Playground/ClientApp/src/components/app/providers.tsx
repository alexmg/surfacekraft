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
import { AguiProvider } from "@/lib/agui-client";
import { A2uiSurfaceRuntimeProvider } from "@/lib/a2ui-engine";
import { playgroundUI } from "@/a2ui/catalog/catalog";
import { CATALOG_ID } from "@/a2ui/catalog/ids";
import { codeAnalyzerUI } from "@/a2ui/code-analyzer/catalog";
import { CODE_ANALYZER_CATALOG_ID } from "@/a2ui/code-analyzer/ids";
import { useDesignSystem } from "@/design-systems/context";
import { DESIGN_SYSTEM_THEMES } from "@/design-systems/themes";
import type {
  Format,
  ModelChoice,
  ModelId,
  ValidationMode,
} from "@/lib/model-options";
import { runStore } from "@/lib/run-store";
import { forgetChat } from "./agent-tap";
import { surfaceRenderer } from "./surface-renderer";
import { intelligentUiRenderer } from "@/components/intelligent-ui/intelligent-ui-renderer";
import { mcpAppRenderer } from "@/components/mcp-apps/mcp-app-renderer";

export type Mode = "compose" | "dynamic" | "auto";
export type Rail = "a2ui" | "intelligent-ui" | "mcp-apps" | "auto";
export type CatalogChoiceId = "playground" | "code-analyzer";

export const RAIL_CHOICES: Array<{
  id: Rail;
  label: string;
  shortLabel: string;
  hint: string;
}> = [
  {
    id: "a2ui",
    label: "A2UI v1.0",
    shortLabel: "A2UI",
    hint: "Schema-validated catalog surfaces with multi-design-system switching",
  },
  {
    id: "intelligent-ui",
    label: "Intelligent UI",
    shortLabel: "Intelligent UI",
    hint: "Sandboxed HTML/CSS/SVG/JS widgets for 3D, diagrams, charts & calculators",
  },
  {
    id: "mcp-apps",
    label: "MCP Apps",
    shortLabel: "MCP Apps",
    hint: "Isolated ui:// iframe apps from connected MCP servers via JSON-RPC",
  },
  {
    id: "auto",
    label: "Auto Route",
    shortLabel: "Auto",
    hint: "Automatically routes each prompt across Text, A2UI, Intelligent UI, and MCP Apps",
  },
];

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
    id: "code-analyzer",
    uri: CODE_ANALYZER_CATALOG_ID,
    label: "Code Analyzer v1",
    shortLabel: "Code Analyzer",
    hint: ".NET static analysis (Glider MCP), workspace switching and diff previews",
  },
];

export function catalogUriFor(id: CatalogChoiceId): string {
  return id === "code-analyzer" ? CODE_ANALYZER_CATALOG_ID : CATALOG_ID;
}

type Settings = {
  mode: Mode;
  setMode: (m: Mode) => void;
  rail: Rail;
  setRail: (r: Rail) => void;
  model: ModelId;
  setModel: (m: ModelId) => void;
  format: Format;
  setFormat: (f: Format) => void;
  validationMode: ValidationMode;
  setValidationMode: (v: ValidationMode) => void;
  catalogId: CatalogChoiceId;
  setCatalogId: (c: CatalogChoiceId) => void;
  activeCatalogUri: string;
  /** Models discovered from the .NET server (`GET /api/models`). */
  models: ModelChoice[];
  /** True once the initial `/api/models` request has settled (succeeded, failed, or non-OK). */
  modelsLoaded: boolean;
  /** Re-fetches `GET /api/models` after runtime provider changes. */
  refreshModels: () => Promise<void>;
};

const ModeContext = createContext<Settings>({
  mode: "compose",
  setMode: () => {},
  rail: "a2ui",
  setRail: () => {},
  model: "",
  setModel: () => {},
  format: "express",
  setFormat: () => {},
  validationMode: "repair",
  setValidationMode: () => {},
  catalogId: "playground",
  setCatalogId: () => {},
  activeCatalogUri: CATALOG_ID,
  models: [],
  modelsLoaded: false,
  refreshModels: async () => {},
});
/** The run settings: composition mode, configured model, A2UI format, validation policy, and active catalog. */
export const useMode = () => useContext(ModeContext);

/** Which models can run on the .NET backend (`GET /api/models`). */
function useModelChoices() {
  const [state, setState] = useState<{
    defaultModel: ModelId | null;
    models: ModelChoice[];
    modelsLoaded: boolean;
  }>({ defaultModel: null, models: [], modelsLoaded: false });

  const refreshModels = useCallback(async () => {
    try {
      const r = await fetch("/api/models", { cache: "no-store" });
      if (!r.ok) {
        setState((prev) => (prev.modelsLoaded ? prev : { ...prev, modelsLoaded: true }));
        return;
      }
      const body = (await r.json()) as {
        defaultModel?: string;
        models?: Array<Partial<ModelChoice> & { id: string }>;
      } | null;
      if (!Array.isArray(body?.models)) {
        setState((prev) => (prev.modelsLoaded ? prev : { ...prev, modelsLoaded: true }));
        return;
      }
      const normalized: ModelChoice[] = body.models
        .filter((m) => typeof m?.id === "string" && m.id.length > 0)
        .map((m) => ({
          id: m.id,
          label: m.label ?? m.id,
          note: m.note ?? "",
          available: Boolean(m.available),
          reason: m.reason ?? null,
          providerId: m.providerId ?? null,
          model: m.model ?? null,
          apiMode: m.apiMode ?? null,
          origin: m.origin ?? null,
          isDefault: Boolean(m.isDefault),
        }));
      setState({
        defaultModel: body.defaultModel ?? normalized[0]?.id ?? null,
        models: normalized,
        modelsLoaded: true,
      });
    } catch {
      // Non-fatal in preview/offline mode.
      setState((prev) => (prev.modelsLoaded ? prev : { ...prev, modelsLoaded: true }));
    }
  }, []);

  useEffect(() => {
    void refreshModels();
  }, [refreshModels]);

  return { ...state, refreshModels };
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
 * Model, format, and validation mode kept across visits (`localStorage`), plus the active catalog
 * defaulting to `UI Playground` on every fresh visit or reload.
 */
function useStoredChoice() {
  const [model, setModelState] = useState<ModelId>("");
  const [format, setFormatState] = useState<Format>("express");
  const [validationMode, setValidationModeState] =
    useState<ValidationMode>("repair");
  const [rail, setRailState] = useState<Rail>("a2ui");
  const [catalogId, setCatalogIdState] =
    useState<CatalogChoiceId>("playground");
  const latestRef = useRef<{
    model: ModelId;
    format: Format;
    validationMode: ValidationMode;
    rail: Rail;
    catalogId: CatalogChoiceId;
  }>({
    model: "",
    format: "express",
    validationMode: "repair",
    rail: "a2ui",
    catalogId: "playground",
  });
  latestRef.current = { model, format, validationMode, rail, catalogId };

  useEffect(() => {
    try {
      const saved = JSON.parse(localStorage.getItem(SETTINGS_KEY) ?? "{}") as {
        model?: ModelId;
        format?: Format;
        validationMode?: ValidationMode;
        rail?: Rail;
        catalogId?: unknown;
      };
      if (typeof saved.model === "string" && saved.model.length > 0)
        setModelState(saved.model);
      if (saved.format === "json" || saved.format === "express")
        setFormatState(saved.format);
      if (
        saved.validationMode === "strict" ||
        saved.validationMode === "repair"
      )
        setValidationModeState(saved.validationMode);
      if (
        saved.rail === "a2ui" ||
        saved.rail === "intelligent-ui" ||
        saved.rail === "mcp-apps" ||
        saved.rail === "auto"
      )
        setRailState(saved.rail);
      else if ((saved.rail as string | undefined) === "open-gen-ui")
        setRailState("intelligent-ui");
      // Clear any legacy catalogId persisted by earlier builds so UI Playground stays the default on open.
      if ("catalogId" in saved) {
        delete saved.catalogId;
        localStorage.setItem(SETTINGS_KEY, JSON.stringify(saved));
      }
    } catch {}

    resetCatalogOnReload();
    try {
      const sessionCatalog = sessionStorage.getItem(CATALOG_SESSION_KEY);
      if (sessionCatalog === "code-analyzer") {
        setCatalogIdState("code-analyzer");
      }
    } catch {}
  }, []);

  const saveSettings = useCallback(
    (next: {
      model?: ModelId;
      format?: Format;
      validationMode?: ValidationMode;
      rail?: Rail;
    }) => {
      try {
        localStorage.setItem(
          SETTINGS_KEY,
          JSON.stringify({
            model: latestRef.current.model,
            format: latestRef.current.format,
            validationMode: latestRef.current.validationMode,
            rail: latestRef.current.rail,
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

  const setValidationMode = useCallback(
    (v: ValidationMode) => {
      setValidationModeState(v);
      saveSettings({ validationMode: v });
    },
    [saveSettings],
  );

  const setRail = useCallback(
    (r: Rail) => {
      setRailState(r);
      saveSettings({ rail: r });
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
    validationMode,
    rail,
    catalogId,
    setModelForNow: setModelState,
    setModel,
    setFormat,
    setValidationMode,
    setRail,
    setCatalogId,
  };
}

const RENDERERS = [surfaceRenderer, intelligentUiRenderer, mcpAppRenderer];

export function Providers({ children }: { children: React.ReactNode }) {
  const { id: designSystemId } = useDesignSystem();
  const [mode, setMode] = useState<Mode>("compose");
  const {
    model,
    setModel,
    format,
    setFormat,
    validationMode,
    setValidationMode,
    rail,
    setRail,
    catalogId,
    setCatalogId,
    setModelForNow,
  } = useStoredChoice();
  const activeCatalogUri = catalogUriFor(catalogId);
  const activeUi = catalogId === "code-analyzer" ? codeAnalyzerUI : playgroundUI;
  const activeTheme = DESIGN_SYSTEM_THEMES[designSystemId];
  const { defaultModel, models, modelsLoaded, refreshModels } = useModelChoices();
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
      __setRail?: (r: Rail) => void;
      __a2uiMode?: Mode;
      __a2uiRail?: Rail;
      __a2uiModel?: ModelId;
      __a2uiFormat?: Format;
      __a2uiValidationMode?: ValidationMode;
      __a2uiStrict?: boolean;
      __a2uiCatalogId?: CatalogChoiceId;
      __a2uiCatalogUri?: string;
      __setFormat?: (f: Format) => void;
      __setValidationMode?: (v: ValidationMode) => void;
      __setModel?: (m: ModelId) => void;
      __setCatalogId?: (c: CatalogChoiceId) => void;
    };
    w.__setMode = setMode;
    w.__setRail = setRail;
    w.__setFormat = setFormat;
    w.__setValidationMode = setValidationMode;
    w.__setModel = setModel;
    w.__setCatalogId = setCatalogId;
    w.__a2uiMode = mode;
    w.__a2uiRail = rail;
    w.__a2uiModel = model;
    w.__a2uiFormat = format;
    w.__a2uiValidationMode = validationMode;
    w.__a2uiStrict = validationMode === "strict";
    w.__a2uiCatalogId = catalogId;
    w.__a2uiCatalogUri = activeCatalogUri;
  }, [
    mode,
    rail,
    model,
    format,
    validationMode,
    catalogId,
    activeCatalogUri,
    setRail,
    setFormat,
    setValidationMode,
    setModel,
    setCatalogId,
  ]);
  // `properties` reach the agent as `forwardedProps`.
  const properties = useMemo(
    () => ({
      mode,
      rail,
      model,
      format,
      catalogId: activeCatalogUri,
      validationMode,
      strict: validationMode === "strict",
    }),
    [mode, rail, model, format, activeCatalogUri, validationMode],
  );
  return (
    <ModeContext.Provider
      value={{
        mode,
        setMode,
        rail,
        setRail,
        model,
        setModel,
        format,
        setFormat,
        validationMode,
        setValidationMode,
        catalogId,
        setCatalogId,
        activeCatalogUri,
        models,
        modelsLoaded,
        refreshModels,
      }}
    >
      <AguiProvider
        key={catalogId}
        runtimeUrl="/api/agui"
        properties={properties}
        renderActivityMessages={RENDERERS}
      >
        <A2uiSurfaceRuntimeProvider ui={activeUi} theme={activeTheme}>
          {children}
        </A2uiSurfaceRuntimeProvider>
      </AguiProvider>
    </ModeContext.Provider>
  );
}
