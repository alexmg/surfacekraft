"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Download, ShieldAlert, Sparkles } from "lucide-react";
import { z } from "zod";
import { focusRing } from "@/components/playground/composer";
import { cn } from "@/lib/utils";
import type {
  ActivityMessageRenderer,
  ActivityMessageRenderProps,
} from "@/lib/agui-client";
import { useDesignSystem } from "@/design-systems/context";
import { useSend } from "@/components/app/use-send";
import { runStore } from "@/lib/run-store";
import { useTheme } from "@/lib/theme";
import {
  INTELLIGENT_UI_ACTIVITY_TYPE,
  IntelligentUiContentSchema,
} from "./schema";
import type { IntelligentUiContent } from "./schema";
import { extractCompleteStyles, processPartialHtml } from "./process-partial-html";
import { buildDesignSystemSandboxCss } from "./theme-css";
import {
  assembleStandaloneHtml,
  buildFinalSrcDoc,
  buildPreviewSrcDoc,
} from "./frame-content";
import { createSandboxFrame } from "./sandbox-frame";
import type { SandboxFrameHandle, SandboxRemoteApi } from "./sandbox-frame";

const THROTTLE_MS = 250;

interface FrameScriptRunner {
  frame: SandboxFrameHandle;
  chain: Promise<void>;
  jsFunctionsRan: boolean;
  executedExprCount: number;
  cancelled: boolean;
}

const sendPromptArgsSchema = z.object({
  text: z.string().trim().min(1).max(4000),
});

const openLinkArgsSchema = z.object({
  url: z.string().url(),
});

const DEFAULT_LOADING_PHRASES = [
  "Sketching layout",
  "Styling components",
  "Wiring interactions",
  "Rendering sandbox",
];

function shouldFlushImmediately(
  prev: IntelligentUiContent | null,
  next: IntelligentUiContent,
): boolean {
  if (next.cssComplete && (!prev || !prev.cssComplete)) return true;
  if (next.htmlComplete) return true;
  if (next.generating === false) return true;
  if (next.jsFunctions && (!prev || !prev.jsFunctions)) return true;
  if (next.jsFunctionsComplete && (!prev || !prev.jsFunctionsComplete)) return true;
  if ((next.jsExpressions?.length ?? 0) > (prev?.jsExpressions?.length ?? 0))
    return true;
  if (next.html?.length && (!prev || !prev.html?.length)) return true;
  return false;
}

function IntelligentUiActivityView({
  content,
  message,
}: ActivityMessageRenderProps<IntelligentUiContent>) {
  const [throttled, setThrottled] = useState<IntelligentUiContent>(content);
  const [prevContent, setPrevContent] = useState<IntelligentUiContent>(content);
  const latestRef = useRef(content);
  const timerRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  if (content !== prevContent) {
    setPrevContent(content);
    if (shouldFlushImmediately(throttled, content)) {
      setThrottled(content);
    }
  }

  useEffect(() => {
    latestRef.current = content;
  });

  const flush = useCallback(() => {
    timerRef.current = null;
    setThrottled(latestRef.current);
  }, []);

  useEffect(() => {
    if (throttled === content) {
      if (timerRef.current !== null) {
        clearTimeout(timerRef.current);
        timerRef.current = null;
      }
      return;
    }
    if (timerRef.current === null) {
      timerRef.current = setTimeout(flush, THROTTLE_MS);
    }
  }, [content, throttled, flush]);

  useEffect(() => {
    return () => {
      if (timerRef.current !== null) clearTimeout(timerRef.current);
    };
  }, []);

  // Mirror widget payload into runStore for the inspector drawer.
  const widgetKey = message?.id ?? "intelligent-ui";
  const contentSig = JSON.stringify(content);
  useEffect(() => {
    runStore.upsertWidget(widgetKey, content);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [widgetKey, contentSig]);

  return <IntelligentUiSandboxView widgetKey={widgetKey} content={throttled} />;
}

interface PendingHostFunctionConfirmation {
  functionName: string;
  reason: string;
  args: Record<string, unknown>;
  approve: () => void;
  deny: () => void;
}

function IntelligentUiSandboxView({
  widgetKey,
  content,
}: {
  widgetKey: string;
  content: IntelligentUiContent;
}) {
  const { id: designSystemId } = useDesignSystem();
  const isDark = useTheme() === "dark";
  const themeCss = useMemo(
    () => buildDesignSystemSandboxCss(designSystemId, isDark),
    [designSystemId, isDark],
  );
  const themeCssRef = useRef(themeCss);
  themeCssRef.current = themeCss;

  const { send } = useSend();
  const sendRef = useRef(send);
  sendRef.current = send;

  const [pendingConfirmation, setPendingConfirmation] =
    useState<PendingHostFunctionConfirmation | null>(null);

  const endpointPrefix = (content.sandboxEndpointPrefix ?? "/api/intelligent-ui").replace(/\/+$/, "");
  const serverFunctionNamesKey = (content.hostFunctions ?? []).map((f) => f.name).join(",");

  const remoteApi = useMemo<SandboxRemoteApi>(() => {
    const api: SandboxRemoteApi = {
      sendPrompt: async (args) => {
        const parsed = sendPromptArgsSchema.safeParse(args);
        if (!parsed.success) {
          throw new Error("sendPrompt: provide a non-empty text prompt (max 4000 chars).");
        }
        await sendRef.current(parsed.data.text);
        return { ok: true };
      },
      openLink: (args) => {
        const parsed = openLinkArgsSchema.safeParse(args);
        if (!parsed.success) {
          throw new Error("openLink: provide a valid URL.");
        }
        const parsedUrl = new URL(parsed.data.url);
        if (parsedUrl.protocol !== "https:") {
          throw new Error("openLink: only https:// URLs are permitted.");
        }
        window.open(parsedUrl.toString(), "_blank", "noopener,noreferrer");
        return { ok: true };
      },
    };

    const invokeServerFunction = async (
      functionName: string,
      argsObj: Record<string, unknown>,
      confirmed: boolean,
      confirmationToken?: string,
    ): Promise<unknown> => {
      const resp = await fetch(`${endpointPrefix}/invoke`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          functionName,
          arguments: argsObj,
          confirmed,
          ...(confirmationToken ? { confirmationToken } : {}),
        }),
      });
      const body = (await resp.json().catch(() => ({}))) as {
        ok?: boolean;
        status?: string;
        result?: unknown;
        reason?: string;
        confirmationToken?: string;
        error?: string;
      };

      if (resp.status === 202 && body.status === "confirmation_required") {
        return await new Promise<unknown>((resolve, reject) => {
          setPendingConfirmation({
            functionName,
            reason: body.reason ?? `Allow sandbox to invoke '${functionName}'?`,
            args: argsObj,
            approve: () => {
              setPendingConfirmation(null);
              void invokeServerFunction(functionName, argsObj, true, body.confirmationToken)
                .then(resolve, reject);
            },
            deny: () => {
              setPendingConfirmation(null);
              reject(new Error(`User declined host function '${functionName}'.`));
            },
          });
        });
      }

      if (!resp.ok) {
        throw new Error(body.error ?? `Host function '${functionName}' failed (HTTP ${resp.status}).`);
      }

      return body.result ?? { ok: true };
    };

    for (const fnName of serverFunctionNamesKey.split(",").filter(Boolean)) {
      if (fnName === "sendPrompt" || fnName === "openLink") continue;
      api[fnName] = (rawArgs) => {
        const argsObj = rawArgs && typeof rawArgs === "object"
          ? (rawArgs as Record<string, unknown>)
          : {};
        return invokeServerFunction(fnName, argsObj, false);
      };
    }

    return api;
  }, [endpointPrefix, serverFunctionNamesKey]);

  const initialHeight = content.initialHeight ?? 320;
  const [autoHeight, setAutoHeight] = useState<number | null>(null);
  const [scriptError, setScriptError] = useState<string | null>(null);

  const fullHtml =
    content.htmlComplete && content.html?.length
      ? content.html.join("")
      : undefined;
  const css = content.cssComplete ? content.css : undefined;
  const cssRef = useRef(css);
  cssRef.current = css;

  const cssReady = Boolean(content.cssComplete);
  const partialHtml =
    !content.htmlComplete && content.html?.length
      ? content.html.join("")
      : undefined;
  const previewBody = partialHtml ? processPartialHtml(partialHtml) : undefined;
  const previewStyles = partialHtml ? extractCompleteStyles(partialHtml) : "";
  const hasPreview = cssReady && Boolean(previewBody?.trim());
  const hasVisibleSandbox = Boolean(fullHtml) || hasPreview;

  const containerRef = useRef<HTMLDivElement>(null);
  const previewRef = useRef<SandboxFrameHandle | null>(null);
  const finalRef = useRef<SandboxFrameHandle | null>(null);
  const runnerRef = useRef<FrameScriptRunner | null>(null);
  const [frameVersion, setFrameVersion] = useState(0);

  // Loading phrase rotation while waiting for cssComplete / first preview
  const phrases = content.placeholderMessages?.length
    ? content.placeholderMessages
    : DEFAULT_LOADING_PHRASES;
  const isGenerating = content.generating !== false;
  const showLoading = isGenerating && !hasVisibleSandbox;
  const [phraseIdx, setPhraseIdx] = useState(0);
  useEffect(() => {
    if (!showLoading) return;
    const id = setInterval(
      () => setPhraseIdx((i) => (i + 1) % phrases.length),
      1800,
    );
    return () => clearInterval(id);
  }, [showLoading, phrases.length]);

  // Effect 1: Preview sandbox lifecycle while HTML streams
  useEffect(() => {
    const container = containerRef.current;
    if (!container || fullHtml || !hasPreview || previewRef.current) return;

    const nonce = crypto.randomUUID();
    const frame = createSandboxFrame({
      container,
      srcDoc: buildPreviewSrcDoc(
        nonce,
        themeCssRef.current,
        css,
        previewStyles,
        previewBody,
        content.csp,
      ),
      nonce,
      remoteApi: {},
      onHeight: (h) => setAutoHeight(h),
    });
    previewRef.current = frame;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [hasPreview, fullHtml]);

  // Effect 1b: Push incremental preview updates
  useEffect(() => {
    const preview = previewRef.current;
    if (!preview || !previewBody) return;
    preview.updatePreview(css ?? "", previewBody);
  }, [css, previewBody]);

  // Effect 2: Final sandbox lifecycle once htmlComplete arrives
  useEffect(() => {
    const container = containerRef.current;
    if (!container || !fullHtml) return;

    if (previewRef.current) {
      previewRef.current.destroy();
      previewRef.current = null;
    }

    setScriptError(null);

    const nonce = crypto.randomUUID();
    const frame = createSandboxFrame({
      container,
      srcDoc: buildFinalSrcDoc(
        nonce,
        themeCssRef.current,
        fullHtml,
        cssRef.current,
        Object.keys(remoteApi),
        content.csp,
        content.importMap,
      ),
      nonce,
      remoteApi,
      onHeight: (h) => setAutoHeight(h),
      // Keep the first (root-cause) error rather than letting cascading ReferenceErrors overwrite it.
      onScriptError: (err) => setScriptError((prev) => prev ?? err),
    });

    const runner: FrameScriptRunner = {
      frame,
      chain: frame.ready,
      jsFunctionsRan: false,
      executedExprCount: 0,
      cancelled: false,
    };
    finalRef.current = frame;
    runnerRef.current = runner;
    setFrameVersion((v) => v + 1);

    return () => {
      runner.cancelled = true;
      frame.destroy();
      if (finalRef.current === frame) finalRef.current = null;
      if (runnerRef.current === runner) runnerRef.current = null;
    };
  }, [fullHtml, remoteApi]);

  // Effect 3: Sync live design-system & light/dark theme changes without tearing down iframe state
  useEffect(() => {
    previewRef.current?.updateTheme(themeCss);
    finalRef.current?.updateTheme(themeCss);
  }, [themeCss]);

  // Effect 3b: Sync late-arriving widget CSS into the mounted final frame without losing JS state
  useEffect(() => {
    if (css !== undefined) {
      finalRef.current?.updateWidgetCss(css);
    }
  }, [css]);

  // Effect 4: Strictly ordered script execution per mounted final frame
  // Guarantees jsFunctions always executes once before any jsExpressions, even under
  // out-of-order streaming, late htmlComplete, buffered replay, or React StrictMode remounts.
  useEffect(() => {
    const runner = runnerRef.current;
    if (!runner || runner.cancelled) return;

    const jsFunctions = content.jsFunctions;
    if (
      !runner.jsFunctionsRan &&
      jsFunctions &&
      jsFunctions.trim() &&
      (content.jsFunctionsComplete !== false || content.generating === false)
    ) {
      runner.jsFunctionsRan = true;
      runner.chain = runner.chain.then(async () => {
        if (runner.cancelled) return;
        await runner.frame.run(jsFunctions);
      });
    }

    const canRunExpressions =
      runner.jsFunctionsRan ||
      content.jsFunctionsComplete === true ||
      content.generating === false;

    const exprs = content.jsExpressions;
    if (canRunExpressions && exprs && exprs.length > runner.executedExprCount) {
      const nextBatch = exprs.slice(runner.executedExprCount);
      runner.executedExprCount = exprs.length;
      runner.chain = runner.chain.then(async () => {
        for (const expr of nextBatch) {
          if (runner.cancelled) return;
          await runner.frame.run(expr);
        }
      });
    }
  }, [
    frameVersion,
    content.jsFunctions,
    content.jsFunctionsComplete,
    content.jsExpressions,
    content.generating,
  ]);

  // Cleanup any preview sandbox on unmount
  useEffect(() => {
    return () => {
      previewRef.current?.destroy();
      previewRef.current = null;
      finalRef.current?.destroy();
      finalRef.current = null;
    };
  }, []);

  const isComplete = !isGenerating && Boolean(content.htmlComplete);
  const height = autoHeight ?? initialHeight;

  const handleDownloadHtml = () => {
    const standalone = assembleStandaloneHtml(content, themeCss);
    const blob = new Blob([standalone], { type: "text/html;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = "open-intelligent-ui-widget.html";
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  };

  return (
    <div className="group relative w-full" data-intelligent-ui-frame>
      <div
        ref={containerRef}
        style={{
          position: "relative",
          width: "100%",
          height: `${height}px`,
          borderRadius: "8px",
          overflow: "hidden",
          transition: "height 180ms ease-out",
        }}
        className={
          hasVisibleSandbox
            ? "bg-transparent"
            : "border border-[var(--pg-line)] bg-[var(--pg-panel)]"
        }
      >
        {showLoading ? (
          <div
            role="status"
            aria-live="polite"
            className="absolute inset-0 flex items-center justify-center gap-2 text-[12.5px] font-medium text-[var(--pg-dim)]"
          >
            <span
              aria-hidden
              className="size-3 animate-spin rounded-full border-2 border-[var(--pg-line-strong)] border-t-foreground motion-reduce:animate-none"
            />
            <span>{phrases[phraseIdx % phrases.length]}…</span>
          </div>
        ) : null}
      </div>

      {isComplete ? (
        <button
          type="button"
          onClick={handleDownloadHtml}
          title="Download standalone HTML"
          aria-label="Download standalone HTML"
          className={cn(
            "absolute right-2 top-2 inline-flex h-7 items-center gap-1 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)]/90 px-2 font-mono text-[11px] text-[var(--pg-dim)] opacity-0 backdrop-blur-sm transition-opacity hover:border-[var(--pg-line-strong)] hover:text-foreground focus-visible:opacity-100 group-hover:opacity-100",
            focusRing,
          )}
        >
          <Download className="size-3" aria-hidden />
          HTML
        </button>
      ) : null}

      {pendingConfirmation ? (
        <div
          role="alert"
          data-intelligent-ui-confirm
          className="mt-2 flex flex-wrap items-center justify-between gap-2 rounded-[6px] border border-amber-500/40 bg-amber-500/10 px-3 py-2 text-[12px] text-foreground"
        >
          <span className="flex min-w-0 flex-1 items-center gap-2">
            <ShieldAlert className="size-3.5 flex-none text-amber-500" aria-hidden />
            <span className="min-w-0 truncate">
              <strong className="font-mono">{pendingConfirmation.functionName}</strong>: {pendingConfirmation.reason}
            </span>
          </span>
          <div className="flex flex-none items-center gap-2">
            <button
              type="button"
              data-intelligent-ui-deny
              onClick={pendingConfirmation.deny}
              className={cn(
                "rounded-md border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2 py-1 text-[11.5px] font-medium hover:bg-[var(--pg-raised)]",
                focusRing,
              )}
            >
              Deny
            </button>
            <button
              type="button"
              data-intelligent-ui-allow
              onClick={pendingConfirmation.approve}
              className={cn(
                "rounded-md bg-amber-600 px-2 py-1 text-[11.5px] font-medium text-white hover:bg-amber-700",
                focusRing,
              )}
            >
              Allow once
            </button>
          </div>
        </div>
      ) : null}

      {scriptError ? (
        <div
          role="alert"
          data-intelligent-ui-error
          className="mt-2 flex flex-wrap items-center justify-between gap-2 rounded-[6px] border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-2.5 py-2 text-[12px] text-[var(--wb-amber)]"
        >
          <span className="min-w-0 flex-1 font-mono text-[11.5px]">
            Sandbox script error: {scriptError}
          </span>
          <button
            type="button"
            data-intelligent-ui-ask-fix
            onClick={() => {
              const snippet = [content.jsFunctions, ...(content.jsExpressions ?? [])]
                .filter(Boolean)
                .join("\n")
                .slice(0, 1500);
              void sendRef.current(
                `Fix the sandbox JavaScript error in the widget above: "${scriptError}". Regenerate the widget cleanly.`,
                {
                  forwardedProps: {
                    intelligentUi: {
                      runtimeError: {
                        widgetMessageId: widgetKey,
                        errorMessage: scriptError,
                        ...(snippet ? { sourceSnippet: snippet } : {}),
                      },
                    },
                  },
                },
              );
            }}
            className={cn(
              "inline-flex h-7 flex-none items-center gap-1 rounded-[6px] border border-[var(--wb-amber-line)] bg-[var(--pg-panel)] px-2 text-[11.5px] font-medium text-foreground transition-colors hover:bg-[var(--pg-raised)]",
              focusRing,
            )}
          >
            <Sparkles className="size-3 text-[var(--wb-amber)]" aria-hidden />
            Ask agent to fix
          </button>
        </div>
      ) : null}
    </div>
  );
}

export const intelligentUiRenderer: ActivityMessageRenderer<IntelligentUiContent> = {
  activityType: INTELLIGENT_UI_ACTIVITY_TYPE,
  content: IntelligentUiContentSchema,
  render: IntelligentUiActivityView,
};
