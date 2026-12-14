"use client";

import {
  Fragment,
  createContext,
  createElement,
  useCallback,
  useContext,
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import type { CSSProperties, ComponentType, ReactNode } from "react";
import { z } from "zod";
import {
  A2UI_ACTIVITY_TYPE,
  A2UI_COMPONENT_ENVELOPE_KEYS,
  A2UI_ROOT_ID,
  isActionBinding,
  isPathBinding,
  validateOperation,
} from "@/a2ui/protocol";
import type {
  A2UIComponentNode,
  A2UIOperation,
  A2UISurfaceContent,
  CatalogManifest,
} from "@/a2ui/protocol";
import { useOptionalAguiClient } from "@/lib/agui-client";
import type {
  ActivityMessageRenderProps,
  ActivityMessageRenderer,
} from "@/lib/agui-client";
import {
  evalFunctionCall,
  getAt,
  resolveDynamicValue,
  setAt,
} from "./evaluator";
import type { EvalContext } from "./evaluator";
import type { A2uiCatalog, A2uiTheme } from "./schema";

export type A2uiAccessibilityProps = Record<string, unknown>;

const AccessibilityContext = createContext<A2uiAccessibilityProps>({});

export function useA2uiAccessibility(): A2uiAccessibilityProps {
  return useContext(AccessibilityContext);
}

export type A2uiSurfaceRuntimeValue = {
  ui: A2uiCatalog;
  theme?: A2uiTheme;
};

const RuntimeContext = createContext<A2uiSurfaceRuntimeValue | null>(null);

export function useA2uiRuntime(): A2uiSurfaceRuntimeValue | null {
  return useContext(RuntimeContext);
}

export function A2uiSurfaceRuntimeProvider({
  ui,
  theme,
  children,
}: {
  ui: A2uiCatalog;
  theme?: A2uiTheme;
  children: ReactNode;
}) {
  const value = useMemo(() => ({ ui, theme }), [ui, theme]);
  return (
    <RuntimeContext.Provider value={value}>{children}</RuntimeContext.Provider>
  );
}

export type A2uiSurfaceRendererProps =
  ActivityMessageRenderProps<A2UISurfaceContent>;

const isPlainObject = (v: unknown): v is Record<string, unknown> =>
  !!v && typeof v === "object" && !Array.isArray(v);

function cloneValue<T>(v: T): T {
  if (v == null || typeof v !== "object") return v;
  try {
    return structuredClone(v);
  } catch {
    return JSON.parse(JSON.stringify(v)) as T;
  }
}

function capitalize(name: string): string {
  return name ? name[0].toUpperCase() + name.slice(1) : "";
}

function isDarkMode(): boolean {
  if (typeof document === "undefined") return false;
  return document.documentElement.classList.contains("dark");
}

function toAccessibilityProps(
  acc: Record<string, unknown> | undefined,
): A2uiAccessibilityProps {
  if (!acc || typeof acc !== "object") return {};
  const out: A2uiAccessibilityProps = {};
  if (typeof acc.label === "string" && acc.label) out["aria-label"] = acc.label;
  if (typeof acc.description === "string" && acc.description) {
    out["aria-description"] = acc.description;
  }
  if (typeof acc.role === "string" && acc.role) out.role = acc.role;
  if (typeof acc.liveRegion === "string" && acc.liveRegion) {
    out["aria-live"] = acc.liveRegion;
  }
  for (const [k, v] of Object.entries(acc)) {
    if (k.startsWith("aria-") && v !== undefined) out[k] = v;
  }
  return out;
}

type FoldedSurface = {
  surfaceId: string;
  created: boolean;
  deleted: boolean;
  nodes: Map<string, A2UIComponentNode>;
  dataModel: Record<string, unknown>;
  theme?: Record<string, unknown>;
  rejected: Array<{ index: number; reason: string }>;
};

const KNOWN_CATALOG_ALIASES = new Set<string>([
  "https://surfacekraft.dev/a2ui/catalogs/playground/v1",
  "https://surfacekraft.dev/a2ui/catalogs/code-analyzer/v1",
]);

function foldOperations(
  ops: readonly A2UIOperation[],
  manifest: CatalogManifest,
  fallbackSurfaceId: string,
): FoldedSurface {
  const knownSurfaces = new Set<string>();
  const createdSurfaces = new Set<string>();
  const nodes = new Map<string, A2UIComponentNode>();
  let dataModel: Record<string, unknown> = {};
  let theme: Record<string, unknown> | undefined;
  let surfaceId = fallbackSurfaceId;
  let created = false;
  let deleted = false;
  const rejected: Array<{ index: number; reason: string }> = [];

  for (let i = 0; i < ops.length; i++) {
    const op = ops[i];
    const check = validateOperation(op, {
      manifest,
      knownSurfaces,
      createdSurfaces,
    });
    if (!check.ok) {
      rejected.push({ index: i, reason: check.reason });
      continue;
    }

    if (op.createSurface) {
      const cs = op.createSurface;
      surfaceId = cs.surfaceId;
      knownSurfaces.add(cs.surfaceId);
      createdSurfaces.add(cs.surfaceId);
      created = true;
      deleted = false;
      if (isPlainObject(cs.dataModel)) {
        dataModel = cloneValue(cs.dataModel);
      }
      if (isPlainObject(cs.theme)) {
        theme = cs.theme;
      }
      if (Array.isArray(cs.components)) {
        for (const c of cs.components) {
          nodes.set(c.id, c);
        }
      }
    } else if (op.updateComponents) {
      for (const c of op.updateComponents.components) {
        nodes.set(c.id, c);
      }
    } else if (op.updateDataModel) {
      const path = op.updateDataModel.path ?? "/";
      dataModel = setAt(dataModel, path, cloneValue(op.updateDataModel.value));
    } else if (op.deleteSurface) {
      deleted = true;
      knownSurfaces.delete(op.deleteSurface.surfaceId);
      createdSurfaces.delete(op.deleteSurface.surfaceId);
      nodes.clear();
    }
  }

  return { surfaceId, created, deleted, nodes, dataModel, theme, rejected };
}

const useIsomorphicLayoutEffect =
  typeof window !== "undefined" ? useLayoutEffect : useEffect;

export function A2uiSurfaceView({
  content,
  agent,
}: A2uiSurfaceRendererProps) {
  const runtime = useA2uiRuntime();
  const aguiClient = useOptionalAguiClient();
  const [dark, setDark] = useState(false);

  useIsomorphicLayoutEffect(() => {
    const sync = () => setDark(isDarkMode());
    sync();
    if (typeof MutationObserver === "undefined") return;
    const obs = new MutationObserver(sync);
    obs.observe(document.documentElement, {
      attributes: true,
      attributeFilter: ["class"],
    });
    return () => obs.disconnect();
  }, []);

  const ops = useMemo(
    () => (Array.isArray(content?.operations) ? content.operations : []),
    [content?.operations],
  );

  const manifest = useMemo<CatalogManifest>(() => {
    const allowedIds = new Set<string>(KNOWN_CATALOG_ALIASES);
    if (runtime?.ui.id) allowedIds.add(runtime.ui.id);
    if (content?.catalogId) allowedIds.add(content.catalogId);
    return {
      catalogIds: [...allowedIds],
      components: runtime?.ui.manifestComponents ?? {},
    };
  }, [runtime?.ui, content?.catalogId]);

  const folded = useMemo(
    () => foldOperations(ops, manifest, content?.surfaceId || "surface"),
    [ops, manifest, content?.surfaceId],
  );

  const serverDataSig = useMemo(
    () => JSON.stringify(folded.dataModel),
    [folded.dataModel],
  );
  const lastServerSigRef = useRef<string>("");
  const [localDataModel, setLocalDataModel] = useState<Record<string, unknown>>(
    () => folded.dataModel,
  );
  const dataModelRef = useRef<Record<string, unknown>>(localDataModel);
  dataModelRef.current = localDataModel;

  useEffect(() => {
    if (serverDataSig !== lastServerSigRef.current) {
      lastServerSigRef.current = serverDataSig;
      const cloned = cloneValue(folded.dataModel);
      dataModelRef.current = cloned;
      setLocalDataModel(cloned);
    }
  }, [serverDataSig, folded.dataModel]);

  const updateDataPath = useCallback((path: string, value: unknown) => {
    const next = setAt(dataModelRef.current, path, value);
    dataModelRef.current = next;
    setLocalDataModel(next);
  }, []);

  const dispatchAction = useCallback(
    async (
      sourceComponentId: string,
      binding: unknown,
      evalCtx: EvalContext,
    ) => {
      if (!isActionBinding(binding)) return;
      const latestCtx: EvalContext = {
        ...evalCtx,
        dataModel: dataModelRef.current,
      };
      if ("functionCall" in binding) {
        evalFunctionCall(binding.functionCall, latestCtx);
        return;
      }
      const ev = binding.event;
      const resolvedContext = ev.context
        ? (resolveDynamicValue(ev.context, latestCtx) as Record<
            string,
            unknown
          >)
        : {};
      const actionPayload = {
        name: ev.name,
        surfaceId: folded.surfaceId,
        sourceComponentId,
        timestamp: new Date().toISOString(),
        context: resolvedContext,
      };

      if (agent && aguiClient && !agent.isRunning) {
        const contextKeys = Object.keys(resolvedContext);
        const promptText =
          contextKeys.length > 0
            ? `${ev.name} ${JSON.stringify(resolvedContext)}`
            : ev.name;
        await agent.addMessage({
          id: crypto.randomUUID(),
          role: "user",
          content: promptText,
        });
        await aguiClient.runAgent({
          agent,
          forwardedProps: {
            a2ui: {
              surfaceId: folded.surfaceId,
              action: actionPayload,
            },
          },
        });
      }
    },
    [agent, aguiClient, folded.surfaceId],
  );

  const themeStyle = useMemo<CSSProperties>(() => {
    const vars: Record<string, string> = {};
    const theme = runtime?.theme;
    if (theme) {
      for (const [k, v] of Object.entries(theme)) {
        if (k.startsWith("--") && typeof v === "string") vars[k] = v;
      }
      if (dark && theme.dark) {
        for (const [k, v] of Object.entries(theme.dark)) {
          if (k.startsWith("--") && typeof v === "string") vars[k] = v;
        }
      }
    }
    if (folded.theme) {
      for (const [k, v] of Object.entries(folded.theme)) {
        if (k.startsWith("--") && typeof v === "string") vars[k] = v;
      }
    }
    return vars as CSSProperties;
  }, [runtime?.theme, folded.theme, dark]);

  if (!runtime || folded.deleted || !folded.created) {
    return null;
  }

  const rootNode = folded.nodes.get(A2UI_ROOT_ID);
  if (!rootNode) {
    return null;
  }

  const renderNode = (
    nodeId: string,
    ctx: EvalContext,
    ancestors: Set<string>,
  ): ReactNode => {
    if (ancestors.has(nodeId) || ancestors.size > 64) return null;
    const node = folded.nodes.get(nodeId);
    if (!node) return null;

    const def = runtime.ui.components.get(node.component);
    if (!def) return null;

    const nextAncestors = new Set(ancestors);
    nextAncestors.add(nodeId);

    const spec = runtime.ui.manifestComponents[node.component];
    const slots: Record<string, "single" | "multiple"> = {
      ...(spec?.slots ?? {}),
      ...(def.slots ?? {}),
    };
    const events: Record<string, unknown> = {
      ...(spec?.events ?? {}),
      ...(def.events ?? {}),
    };
    const writableSet = new Set<string>([
      ...(spec?.writable ?? []),
      ...(def.writable ?? []),
    ]);

    const resolvedProps: Record<string, unknown> = {};

    for (const [key, raw] of Object.entries(node)) {
      if (
        key === "id" ||
        key === "component" ||
        A2UI_COMPONENT_ENVELOPE_KEYS.has(key)
      ) {
        continue;
      }

      if (slots[key] === "single") {
        resolvedProps[key] =
          typeof raw === "string" && raw
            ? renderNode(raw, ctx, nextAncestors)
            : null;
        continue;
      }

      if (slots[key] === "multiple") {
        if (Array.isArray(raw)) {
          resolvedProps[key] = raw
            .filter((cid): cid is string => typeof cid === "string" && !!cid)
            .map((cid, idx) => (
              <Fragment key={`${cid}-${idx}`}>
                {renderNode(cid, ctx, nextAncestors)}
              </Fragment>
            ));
        } else if (
          isPlainObject(raw) &&
          typeof raw.componentId === "string" &&
          typeof raw.path === "string"
        ) {
          const listVal = getAt(ctx.dataModel, raw.path, ctx.itemScope);
          if (Array.isArray(listVal)) {
            const tplId = raw.componentId;
            resolvedProps[key] = listVal.map((item, idx) => (
              <Fragment key={`${tplId}-${idx}`}>
                {renderNode(
                  tplId,
                  {
                    dataModel: ctx.dataModel,
                    itemScope: item,
                    locals: { ...(ctx.locals ?? {}), index: idx },
                  },
                  nextAncestors,
                )}
              </Fragment>
            ));
          } else {
            resolvedProps[key] = [];
          }
        } else {
          resolvedProps[key] = [];
        }
        continue;
      }

      if (key in events || isActionBinding(raw)) {
        resolvedProps[key] = isActionBinding(raw)
          ? (callArgs?: Record<string, unknown>) =>
              dispatchAction(node.id, raw, {
                ...ctx,
                locals: { ...(ctx.locals ?? {}), ...(callArgs ?? {}) },
              })
          : undefined;
        continue;
      }

      resolvedProps[key] = resolveDynamicValue(raw, ctx);
    }

    if (node.component === "Tabs" && Array.isArray(resolvedProps.tabs)) {
      resolvedProps.tabs = resolvedProps.tabs.map((tab) => {
        if (!isPlainObject(tab)) return tab;
        const childId = typeof tab.child === "string" ? tab.child : undefined;
        const rendered =
          childId && folded.nodes.has(childId)
            ? renderNode(childId, ctx, nextAncestors)
            : tab.content;
        return { ...tab, content: rendered };
      });
    }

    for (const wProp of writableSet) {
      const rawVal = node[wProp];
      if (isPathBinding(rawVal)) {
        const ptr = rawVal["@path"];
        resolvedProps[`set${capitalize(wProp)}`] = (nextVal: unknown) =>
          updateDataPath(ptr, nextVal);
      }
    }

    const accessibility = toAccessibilityProps(node.accessibility);
    const renderedElement = createElement(
      def.component as ComponentType<Record<string, unknown>>,
      resolvedProps,
    );

    return (
      <AccessibilityContext.Provider key={node.id} value={accessibility}>
        {renderedElement}
      </AccessibilityContext.Provider>
    );
  };

  return (
    <div
      data-a2ui-surface=""
      className="a2ui-surface"
      style={themeStyle}
    >
      {renderNode(
        A2UI_ROOT_ID,
        { dataModel: localDataModel },
        new Set<string>(),
      )}
    </div>
  );
}

export const a2uiSurfaceRenderer: ActivityMessageRenderer<A2UISurfaceContent> =
  {
    activityType: A2UI_ACTIVITY_TYPE,
    content: z.any() as unknown as z.ZodType<A2UISurfaceContent>,
    render: A2uiSurfaceView,
  };
