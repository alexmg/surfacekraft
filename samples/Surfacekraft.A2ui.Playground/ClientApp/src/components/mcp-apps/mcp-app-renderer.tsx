"use client";

import { useEffect, useRef, useState } from "react";
import { ShieldAlert } from "lucide-react";
import type { ActivityMessageRenderer } from "@/lib/agui-client";
import { useDesignSystem } from "@/design-systems/context";
import { useSend } from "@/components/app/use-send";
import { buildDesignSystemSandboxCss } from "@/components/intelligent-ui/theme-css";
import { focusRing } from "@/components/playground/composer";
import { runStore } from "@/lib/run-store";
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

function useIsDarkTheme(): boolean {
  const [dark, setDark] = useState(false);

  useEffect(() => {
    const read = () => document.documentElement.classList.contains("dark");
    setDark(read());
    const observer = new MutationObserver(() => setDark(read()));
    observer.observe(document.documentElement, {
      attributes: true,
      attributeFilter: ["class"],
    });
    return () => observer.disconnect();
  }, []);

  return dark;
}

export function McpAppActivityView({
  activityKey,
  content,
}: {
  activityKey: string;
  content: McpAppContent;
}) {
  const { id: designSystemId } = useDesignSystem();
  const isDark = useIsDarkTheme();
  const { send } = useSend();

  const containerRef = useRef<HTMLDivElement>(null);
  const frameRef = useRef<McpAppFrameHandle | null>(null);
  const denyBtnRef = useRef<HTMLButtonElement>(null);
  const sendRef = useRef(send);
  sendRef.current = send;

  const [height, setHeight] = useState(260);
  const [resolvedHtml, setResolvedHtml] = useState<string | null>(content.html ?? null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [pendingConfirmation, setPendingConfirmation] = useState<PendingToolConfirmation | null>(null);

  // Move keyboard focus to the safe default action (Deny) when a high-stakes tool confirmation opens.
  useEffect(() => {
    if (pendingConfirmation) {
      denyBtnRef.current?.focus();
    }
  }, [pendingConfirmation]);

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
  }, [content.html, content.resourcePending, content.resourceUrl]);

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
      initialToolInput: content.toolInput,
      initialToolResult: content.toolResult,
      onHeight: (h) => setHeight(h),
      onSendMessage: (text) => {
        void sendRef.current(text);
      },
      onConfirmationRequest: (pending) => {
        setPendingConfirmation(pending);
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

  // Push updated toolResult deltas without rebuilding the iframe
  useEffect(() => {
    if (content.toolResult !== undefined) {
      frameRef.current?.pushToolResult(content.toolResult);
    }
  }, [content.toolResult]);

  // Live theme CSS updates without destroying iframe state
  useEffect(() => {
    const css = buildDesignSystemSandboxCss(designSystemId, isDark);
    frameRef.current?.updateTheme(css);
  }, [designSystemId, isDark]);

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

      {pendingConfirmation ? (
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
                    {pendingConfirmation.toolName}
                  </strong>
                  <span className="rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0 font-mono text-[11px] text-[var(--pg-dim)]">
                    {pendingConfirmation.serverName}
                  </span>
                </div>
                <p className="text-[12.5px] text-muted-foreground">
                  {pendingConfirmation.reason}
                </p>
              </div>
            </div>
            <div className="flex flex-none items-center gap-2">
              <button
                ref={denyBtnRef}
                type="button"
                data-mcp-app-deny
                onClick={() => {
                  pendingConfirmation.deny();
                  setPendingConfirmation(null);
                }}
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
                onClick={() => {
                  pendingConfirmation.approve();
                  setPendingConfirmation(null);
                }}
                className={cn(
                  "rounded-md bg-amber-600 px-2.5 py-1 text-[12px] font-medium text-white hover:bg-amber-700",
                  focusRing,
                )}
              >
                Allow once
              </button>
            </div>
          </div>
          {pendingConfirmation.arguments &&
          Object.keys(pendingConfirmation.arguments).length > 0 ? (
            <pre
              data-mcp-app-confirm-args
              className="wb-scroll max-h-36 overflow-y-auto rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 py-2 font-mono text-[11.5px] leading-relaxed text-muted-foreground"
            >
              {JSON.stringify(pendingConfirmation.arguments, null, 2)}
            </pre>
          ) : null}
        </div>
      ) : null}

      {loadError ? (
        <div className="rounded-lg border border-red-500/30 bg-red-500/10 p-3 text-[13px] text-red-600 dark:text-red-400">
          {loadError}
        </div>
      ) : (
        <div
          ref={containerRef}
          style={{ height: `${height}px` }}
          className={
            content.prefersBorder === false
              ? "w-full overflow-hidden"
              : "w-full overflow-hidden rounded-lg border border-[var(--pg-line)]"
          }
        />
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
