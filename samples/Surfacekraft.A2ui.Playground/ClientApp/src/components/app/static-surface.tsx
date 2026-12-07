"use client";

import { useId, useMemo } from "react";
import type { ReactNode } from "react";
import {
  A2UI_ACTIVITY_TYPE,
  A2UI_CHAT_TARGET,
} from "@/a2ui/protocol";
import type {
  A2UIOperation,
  A2UISurfaceContent,
} from "@/a2ui/protocol";
import { A2uiThreadProvider } from "@/lib/agui-client";
import {
  A2uiSurfaceRuntimeProvider,
  A2uiSurfaceView,
  useA2uiRuntime,
} from "@/lib/a2ui-engine";
import { playgroundUI } from "@/a2ui/catalog/catalog";
import { CATALOG_ID } from "@/a2ui/catalog/ids";
import { codeAnalyzerUI } from "@/a2ui/code-analyzer/catalog";
import { CODE_ANALYZER_CATALOG_ID } from "@/a2ui/code-analyzer/ids";
import { useDesignSystem } from "@/design-systems/context";
import { HOST_CLASS } from "@/design-systems/registry";
import { DESIGN_SYSTEM_THEMES } from "@/design-systems/themes";
import { cn } from "@/lib/utils";
import { surfaceIdOf } from "@/lib/run-store";
import type { A2UIOp } from "@/lib/run-store";

export function resolveStaticUI(catalogId?: string) {
  return catalogId === CODE_ANALYZER_CATALOG_ID ||
    catalogId === "code-analyzer" ||
    catalogId === "glider"
    ? codeAnalyzerUI
    : playgroundUI;
}

function opsCatalogId(ops: A2UIOp[]): string | undefined {
  for (const op of ops) {
    const cid = (op.createSurface as { catalogId?: unknown } | undefined)
      ?.catalogId;
    if (typeof cid === "string" && cid.length > 0) return cid;
  }
  return undefined;
}

/**
 * An A2UI provider with no agent runtime, for pages that show surfaces without
 * a chat (catalog previews, recorded runs on /watch). Mounted once in the
 * root layout; the playground nests its own provider inside it.
 */
export function StaticA2uiProvider({
  children,
  catalogId,
}: {
  children: ReactNode;
  catalogId?: string;
}) {
  const { id } = useDesignSystem();
  const ui = resolveStaticUI(catalogId);
  return (
    <A2uiSurfaceRuntimeProvider ui={ui} theme={DESIGN_SYSTEM_THEMES[id]}>
      {children}
    </A2uiSurfaceRuntimeProvider>
  );
}

/**
 * Renders a list of A2UI 1.0 operations outside the chat, with the same
 * engine and validation the chat uses. Each instance gets its own thread id,
 * so its surface id never collides with another surface on the page.
 */
export function StaticSurface({
  ops,
  className,
  catalogId,
  status = "ready",
}: {
  ops: A2UIOp[];
  className?: string;
  catalogId?: string;
  status?: "streaming" | "ready";
}) {
  const effectiveCatalogId = useMemo(
    () => catalogId ?? opsCatalogId(ops) ?? CATALOG_ID,
    [ops, catalogId],
  );
  const targetUi = resolveStaticUI(effectiveCatalogId);
  const runtime = useA2uiRuntime();
  const body = (
    <Body
      ops={ops}
      className={className}
      catalogId={targetUi.id}
      status={status}
    />
  );
  return runtime?.ui.id === targetUi.id ? (
    body
  ) : (
    <StaticA2uiProvider catalogId={targetUi.id}>{body}</StaticA2uiProvider>
  );
}

function Body({
  ops,
  className,
  catalogId,
  status,
}: {
  ops: A2UIOp[];
  className?: string;
  catalogId: string;
  status: "streaming" | "ready";
}) {
  const threadId = `static-${useId()}`;
  const surfaceId = useMemo(() => surfaceIdOf(ops), [ops]);
  const content = useMemo<A2UISurfaceContent>(
    () => ({
      surfaceId,
      target: A2UI_CHAT_TARGET,
      catalogId,
      operations: ops as unknown as A2UIOperation[],
      status,
      rejected: [],
    }),
    [ops, surfaceId, catalogId, status],
  );
  const message = useMemo(
    () => ({
      id: `static:${surfaceId}`,
      role: "activity" as const,
      activityType: A2UI_ACTIVITY_TYPE,
      content: content as unknown as Record<string, unknown>,
    }),
    [content, surfaceId],
  );
  const ds = useDesignSystem().id;
  return (
    <div className={cn("a2-static", HOST_CLASS[ds], className)} data-ds={ds}>
      <A2uiThreadProvider threadId={threadId}>
        <A2uiSurfaceView
          activityType={A2UI_ACTIVITY_TYPE}
          content={content}
          message={message}
          agent={undefined}
        />
      </A2uiThreadProvider>
    </div>
  );
}
