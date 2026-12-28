"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { Check, Code2, Loader2, RefreshCw, ShieldAlert, X } from "lucide-react";
import type { ActivityMessageRenderer } from "@/lib/agui-client";
import { useDesignSystem } from "@/design-systems/context";
import { useSend } from "@/components/app/use-send";
import { buildDesignSystemSandboxCss } from "@/components/intelligent-ui/theme-css";
import { focusRing } from "@/components/playground/composer";
import { runStore } from "@/lib/run-store";
import { useTheme } from "@/lib/theme";
import { cn } from "@/lib/utils";
import {
  createMcpAppFrame,
  type McpAppFrameHandle,
  type PendingToolConfirmation,
} from "./jsonrpc-bridge";
import {
  MCP_APP_ACTIVITY_TYPE,
  McpAppContentSchema,
  type McpAppContent,
} from "./schema";

type ConfirmationStatus = {
  toolName: string;
  serverName: string;
  state: "running" | "done" | "error";
  detail?: string;
};

function formatArgValue(value: unknown): string {
  if (value === null) return "null";
  if (typeof value === "string") return value;
  if (typeof value === "number" || typeof value === "boolean") return String(value);
  try {
    return JSON.stringify(value);
  } catch {
    return String(value);
  }
}

export function McpAppActivityView({
  activityKey,
  content,
}: {
  activityKey: string;
  content: McpAppContent;
}) {
  const { id: designSystemId } = useDesignSystem();
  const isDark = useTheme() === "dark";
  const { send } = useSend();

  const containerRef = useRef<HTMLDivElement>(null);
  const frameRef = useRef<McpAppFrameHandle | null>(null);
  const denyBtnRef = useRef<HTMLButtonElement>(null);
  const sendRef = useRef(send);
  sendRef.current = send;

  const [height, setHeight] = useState(260);
  const [resolvedHtml, setResolvedHtml] = useState<string | null>(content.html ?? null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [retryNonce, setRetryNonce] = useState(0);
  const [pendingQueue, setPendingQueue] = useState<PendingToolConfirmation[]>([]);
  const [showRawArgs, setShowRawArgs] = useState(false);
  const [confirmStatus, setConfirmStatus] = useState<ConfirmationStatus | null>(null);

  const activeConfirmation = pendingQueue[0] ?? null;

  const handleDeny = useCallback(() => {
    setPendingQueue((prev) => {
      const [head, ...rest] = prev;
      head?.deny();
      return rest;
    });
    setShowRawArgs(false);
  }, []);

  const handleApprove = useCallback(() => {
    const head = pendingQueue[0];
    if (!head) return;
    setPendingQueue((prev) => prev.slice(1));
    setShowRawArgs(false);
    setConfirmStatus({
      toolName: head.toolName,
      serverName: head.serverName,
      state: "running",
    });
    void head.approve().then((result) => {
      setConfirmStatus({
        toolName: head.toolName,
        serverName: head.serverName,
        state: result.ok ? "done" : "error",
        detail: result.error,
      });
    });
  }, [pendingQueue]);

  // Auto-clear completed confirmation banners after a brief readable interval.
  useEffect(() => {
    if (confirmStatus?.state !== "done") return;
    const timer = window.setTimeout(() => setConfirmStatus(null), 4000);
    return () => window.clearTimeout(timer);
  }, [confirmStatus]);

  // Move keyboard focus to the safe default action (Deny) when a high-stakes tool confirmation opens,
  // and bind Escape to deny the active confirmation.
  useEffect(() => {
    if (!activeConfirmation) return;
    denyBtnRef.current?.focus();
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        e.preventDefault();
        handleDeny();
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [activeConfirmation, handleDeny]);

  useEffect(() => {
    if (content.html) {
      setResolvedHtml(content.html);
      setLoadError(null);
      return;
    }

    if (!content.resourcePending || !content.resourceUrl) {
      return;
    }

    let cancelled = false;
    fetch(content.resourceUrl)
      .then(async (res) => {
        if (!res.ok) throw new Error(`Failed to load MCP App resource (HTTP ${res.status}).`);
        return await res.text();
      })
      .then((text) => {
        if (!cancelled) {
          setResolvedHtml(text);
          setLoadError(null);
        }
      })
      .catch((err) => {
        if (!cancelled) {
          setLoadError(err instanceof Error ? err.message : "Failed to load MCP App.");
        }
      });

    return () => {
      cancelled = true;
    };
  }, [content.html, content.resourcePending, content.resourceUrl, retryNonce]);

  // Mirror MCP App state and loaded HTML into runStore so the Protocol Inspector can display HTML, CSP, payloads & bridge traffic.
  useEffect(() => {
    runStore.upsertMcpApp(activityKey, content, resolvedHtml);
  }, [activityKey, content, resolvedHtml]);

  // Mount iframe once HTML is available for this appId
  useEffect(() => {
    const container = containerRef.current;
    if (!container || !resolvedHtml) return;

    const themeCss = buildDesignSystemSandboxCss(designSystemId, isDark);
    const handle = createMcpAppFrame({
      container,
      appId: content.appId,
      serverName: content.serverName ?? content.serverId,
      bridgeBaseUrl: content.bridgeBaseUrl ?? "/api/mcp-apps",
      html: resolvedHtml,
      csp: content.csp,
      permissions: content.permissions,
      themeCss,
      isDark,
      initialToolInput: content.status === "streaming_input" ? undefined : content.toolInput,
      initialPartialToolInput: content.partialToolInput,
      initialToolResult: content.toolResult,
      onHeight: (h) => setHeight(h),
      onSendMessage: (text) => {
        void sendRef.current(text);
      },
      onConfirmationRequest: (pending) => {
        setPendingQueue((prev) => [...prev, pending]);
      },
      onBridgeEvent: (ev) => {
        runStore.addMcpBridgeMessage(activityKey, ev);
      },
    });
    frameRef.current = handle;

    return () => {
      handle.destroy();
      frameRef.current = null;
    };
    // Mount only when appId or resolvedHtml changes; toolResult & theme sync incrementally below.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [content.appId, resolvedHtml]);

  // Push streamed partial tool input updates (SEP-1865 ui/notifications/tool-input-partial)
  useEffect(() => {
    if (content.partialToolInput !== undefined && content.status === "streaming_input") {
      frameRef.current?.pushToolInputPartial(content.partialToolInput);
    }
  }, [content.partialToolInput, content.status]);

  // Push finalized toolInput once streaming_input transitions to loading/ready
  useEffect(() => {
    if (content.toolInput !== undefined && content.status !== "streaming_input") {
      frameRef.current?.pushToolInput(content.toolInput);
    }
  }, [content.toolInput, content.status]);

  // Push updated toolResult deltas without rebuilding the iframe
  useEffect(() => {
    if (content.toolResult !== undefined) {
      frameRef.current?.pushToolResult(content.toolResult);
    }
  }, [content.toolResult]);

  // Live theme CSS & host-context updates without destroying iframe state
  useEffect(() => {
    const css = buildDesignSystemSandboxCss(designSystemId, isDark);
    frameRef.current?.updateTheme(css, isDark);
  }, [designSystemId, isDark]);

  const isLoading = !resolvedHtml && !loadError;
  const argEntries = activeConfirmation?.arguments
    ? Object.entries(activeConfirmation.arguments)
    : [];

  return (
    <div
      className="w-full space-y-2"
      data-mcp-app-frame
      data-mcp-app-id={content.appId}
    >
      <div className="flex flex-wrap items-center justify-between gap-2 text-[12px] text-[var(--pg-dim)]">
        <span className="font-mono">
          {content.serverName ?? content.serverId} · {content.toolName}
        </span>
        <span className="truncate font-mono opacity-80">{content.resourceUri}</span>
      </div>

      {activeConfirmation ? (
        <div
          role="alert"
          data-mcp-app-confirm
          className="space-y-2.5 rounded-lg border border-amber-500/40 bg-amber-500/10 px-3.5 py-3 text-[13px] text-foreground"
        >
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div className="flex min-w-0 items-start gap-2">
              <ShieldAlert className="mt-0.5 size-4 flex-none text-amber-500" aria-hidden />
              <div className="min-w-0 space-y-0.5">
                <div className="flex flex-wrap items-center gap-1.5">
                  <strong className="font-mono text-[12.5px] font-semibold">
                    {activeConfirmation.toolName}
                  </strong>
                  <span className="rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0 font-mono text-[11px] text-[var(--pg-dim)]">
                    {activeConfirmation.serverName}
                  </span>
                  {pendingQueue.length > 1 ? (
                    <span className="rounded-[4px] border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-1.5 py-0 font-mono text-[11px] text-[var(--wb-amber)]">
                      +{pendingQueue.length - 1} queued
                    </span>
                  ) : null}
                </div>
                <p className="text-[12.5px] text-muted-foreground">
                  {activeConfirmation.reason}
                </p>
              </div>
            </div>
            <div className="flex flex-none items-center gap-2">
              <button
                ref={denyBtnRef}
                type="button"
                data-mcp-app-deny
                onClick={handleDeny}
                title="Deny (Esc)"
                className={cn(
                  "rounded-md border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 py-1 text-[12px] font-medium hover:bg-[var(--pg-raised)]",
                  focusRing,
                )}
              >
                Deny
              </button>
              <button
                type="button"
                data-mcp-app-allow
                onClick={handleApprove}
                className={cn(
                  "rounded-md bg-amber-600 px-2.5 py-1 text-[12px] font-medium text-white hover:bg-amber-700",
                  focusRing,
                )}
              >
                Allow once
              </button>
            </div>
          </div>
          {argEntries.length > 0 ? (
            <div className="space-y-1.5" data-mcp-app-confirm-args>
              <div className="flex items-center justify-between gap-2">
                <span className="font-mono text-[11px] text-[var(--pg-dim)]">
                  Arguments ({argEntries.length})
                </span>
                <button
                  type="button"
                  onClick={() => setShowRawArgs((v) => !v)}
                  className={cn(
                    "inline-flex items-center gap-1 rounded-[4px] px-1.5 py-0.5 font-mono text-[11px] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground",
                    focusRing,
                  )}
                >
                  <Code2 className="size-3" aria-hidden />
                  {showRawArgs ? "Key/value" : "Raw JSON"}
                </button>
              </div>
              {showRawArgs ? (
                <pre className="wb-scroll max-h-36 overflow-y-auto rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 py-2 font-mono text-[11.5px] leading-relaxed text-muted-foreground">
                  {JSON.stringify(activeConfirmation.arguments, null, 2)}
                </pre>
              ) : (
                <dl className="grid grid-cols-[auto_minmax(0,1fr)] gap-x-3 gap-y-1 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 py-2 text-[12px]">
                  {argEntries.map(([key, val]) => (
                    <div key={key} className="contents">
                      <dt className="font-mono text-[11.5px] text-[var(--pg-dim)]">
                        {key}
                      </dt>
                      <dd className="min-w-0 break-words font-mono text-[11.5px] text-foreground">
                        {formatArgValue(val)}
                      </dd>
                    </div>
                  ))}
                </dl>
              )}
            </div>
          ) : null}
        </div>
      ) : null}

      {confirmStatus ? (
        <div
          role={confirmStatus.state === "error" ? "alert" : "status"}
          aria-live="polite"
          data-mcp-app-confirm-status={confirmStatus.state}
          className={cn(
            "flex items-center justify-between gap-2 rounded-[6px] border px-3 py-1.5 text-[12px]",
            confirmStatus.state === "error"
              ? "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] text-[var(--wb-red)]"
              : confirmStatus.state === "done"
                ? "border-[var(--wb-blue-line)] bg-[var(--wb-blue-wash)] text-foreground"
                : "border-[var(--pg-line)] bg-[var(--pg-panel)] text-[var(--pg-dim)]",
          )}
        >
          <span className="flex min-w-0 items-center gap-2">
            {confirmStatus.state === "running" ? (
              <Loader2 className="size-3.5 flex-none animate-spin" aria-hidden />
            ) : confirmStatus.state === "done" ? (
              <Check className="size-3.5 flex-none text-[var(--wb-blue)]" aria-hidden />
            ) : (
              <ShieldAlert className="size-3.5 flex-none" aria-hidden />
            )}
            <span className="min-w-0 truncate">
              <span className="font-mono">{confirmStatus.toolName}</span>
              {confirmStatus.state === "running"
                ? ` running on ${confirmStatus.serverName}…`
                : confirmStatus.state === "done"
                  ? ` completed on ${confirmStatus.serverName}.`
                  : `: ${confirmStatus.detail ?? "Tool call failed."}`}
            </span>
          </span>
          {confirmStatus.state !== "running" ? (
            <button
              type="button"
              aria-label="Dismiss status"
              onClick={() => setConfirmStatus(null)}
              className={cn(
                "flex size-5 flex-none items-center justify-center rounded-[4px] opacity-70 hover:opacity-100",
                focusRing,
              )}
            >
              <X className="size-3" aria-hidden />
            </button>
          ) : null}
        </div>
      ) : null}

      {loadError ? (
        <div
          role="alert"
          data-mcp-app-error
          className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] px-3.5 py-3 text-[13px] text-[var(--wb-red)]"
        >
          <span className="min-w-0 flex-1">{loadError}</span>
          {content.resourceUrl ? (
            <button
              type="button"
              data-mcp-app-retry
              onClick={() => {
                setLoadError(null);
                setRetryNonce((n) => n + 1);
              }}
              className={cn(
                "inline-flex h-7 flex-none items-center gap-1.5 rounded-[6px] border border-[var(--wb-red-line)] bg-[var(--pg-panel)] px-2.5 text-[12px] font-medium text-foreground transition-colors hover:bg-[var(--pg-raised)]",
                focusRing,
              )}
            >
              <RefreshCw className="size-3" aria-hidden />
              Retry
            </button>
          ) : null}
        </div>
      ) : (
        <div
          className={cn(
            "relative w-full overflow-hidden",
            content.prefersBorder === false
              ? undefined
              : "rounded-lg border border-[var(--pg-line)]",
          )}
          style={{ height: `${height}px` }}
        >
          <div ref={containerRef} className="h-full w-full" />
          {isLoading ? (
            <div
              role="status"
              aria-live="polite"
              data-mcp-app-loading
              className="absolute inset-0 flex items-center justify-center gap-2 bg-[var(--pg-panel)] text-[12.5px] font-medium text-[var(--pg-dim)]"
            >
              <Loader2 className="size-3.5 animate-spin motion-reduce:animate-none" aria-hidden />
              <span>Loading MCP App…</span>
            </div>
          ) : null}
        </div>
      )}
    </div>
  );
}

export const mcpAppRenderer: ActivityMessageRenderer<McpAppContent> = {
  activityType: MCP_APP_ACTIVITY_TYPE,
  content: McpAppContentSchema,
  render: ({ content, message }) => (
    <McpAppActivityView
      activityKey={message.id || `mcp-app:${content.appId}`}
      content={content}
    />
  ),
};
