"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useTheme } from "next-themes";
import { Download } from "lucide-react";
import { z } from "zod";
import type {
  ActivityMessageRenderer,
  ActivityMessageRenderProps,
} from "@/lib/agui-client";
import { useDesignSystem } from "@/design-systems/context";
import { useSend } from "@/components/app/use-send";
import { runStore } from "@/lib/run-store";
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

  return <IntelligentUiSandboxView content={throttled} />;
}

function IntelligentUiSandboxView({ content }: { content: IntelligentUiContent }) {
  const { id: designSystemId } = useDesignSystem();
  const { resolvedTheme } = useTheme();
  const isDark = resolvedTheme === "dark";
  const themeCss = useMemo(
    () => buildDesignSystemSandboxCss(designSystemId, isDark),
    [designSystemId, isDark],
  );
  const themeCssRef = useRef(themeCss);
  themeCssRef.current = themeCss;

  const { send } = useSend();
  const sendRef = useRef(send);
  sendRef.current = send;

  const remoteApi = useMemo<SandboxRemoteApi>(
    () => ({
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
    }),
    [],
  );

  const initialHeight = content.initialHeight ?? 320;
  const [autoHeight, setAutoHeight] = useState<number | null>(null);
  const [scriptError, setScriptError] = useState<string | null>(null);

  const fullHtml =
    content.htmlComplete && content.html?.length
      ? content.html.join("")
      : undefined;
  const css = content.cssComplete ? content.css : undefined;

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
  const finalReadyRef = useRef(false);
  const pendingScriptsRef = useRef<string[]>([]);
  const jsFunctionsInjectedRef = useRef(false);
  const executedExprCountRef = useRef(0);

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

    let cancelled = false;
    finalReadyRef.current = false;
    jsFunctionsInjectedRef.current = false;
    executedExprCountRef.current = 0;
    pendingScriptsRef.current = [];
    setScriptError(null);

    const nonce = crypto.randomUUID();
    const frame = createSandboxFrame({
      container,
      srcDoc: buildFinalSrcDoc(
        nonce,
        themeCssRef.current,
        fullHtml,
        css,
        Object.keys(remoteApi),
      ),
      nonce,
      remoteApi,
      onHeight: (h) => setAutoHeight(h),
      onScriptError: (err) => setScriptError(err),
    });
    finalRef.current = frame;

    void frame.ready.then(async () => {
      if (cancelled) return;
      finalReadyRef.current = true;
      const queued = pendingScriptsRef.current;
      pendingScriptsRef.current = [];
      for (const code of queued) {
        if (cancelled) return;
        await frame.run(code);
      }
    });

    return () => {
      cancelled = true;
      frame.destroy();
      if (finalRef.current === frame) finalRef.current = null;
      finalReadyRef.current = false;
    };
  }, [fullHtml, css, remoteApi]);

  // Effect 3: Sync live design-system & light/dark theme changes without tearing down iframe state
  useEffect(() => {
    previewRef.current?.updateTheme(themeCss);
    finalRef.current?.updateTheme(themeCss);
  }, [themeCss]);

  // Effect 4: Execute jsFunctions once final sandbox is mounted
  useEffect(() => {
    if (!content.jsFunctions || jsFunctionsInjectedRef.current) return;
    jsFunctionsInjectedRef.current = true;
    const frame = finalRef.current;
    if (finalReadyRef.current && frame) {
      void frame.run(content.jsFunctions);
    } else {
      pendingScriptsRef.current.push(content.jsFunctions);
    }
  }, [content.jsFunctions]);

  // Effect 5: Execute jsExpressions sequentially in arrival order
  useEffect(() => {
    const exprs = content.jsExpressions;
    if (!exprs || exprs.length === 0) return;
    const start = executedExprCountRef.current;
    if (start >= exprs.length) return;
    const nextBatch = exprs.slice(start);
    executedExprCountRef.current = exprs.length;

    const frame = finalRef.current;
    if (finalReadyRef.current && frame) {
      void (async () => {
        for (const expr of nextBatch) {
          await frame.run(expr);
        }
      })();
    } else {
      pendingScriptsRef.current.push(...nextBatch);
    }
  }, [content.jsExpressions?.length]); // eslint-disable-line react-hooks/exhaustive-deps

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
          <div className="absolute inset-0 flex items-center justify-center gap-2 text-[12.5px] font-medium text-[var(--pg-dim)]">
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
          className="absolute right-2 top-2 inline-flex h-7 items-center gap-1 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)]/90 px-2 font-mono text-[11px] text-[var(--pg-dim)] opacity-0 backdrop-blur-sm transition-opacity hover:border-[var(--pg-line-strong)] hover:text-foreground focus-visible:opacity-100 group-hover:opacity-100"
        >
          <Download className="size-3" aria-hidden />
          HTML
        </button>
      ) : null}

      {scriptError ? (
        <p className="mt-2 rounded-[6px] border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-2.5 py-1.5 font-mono text-[11.5px] text-[var(--wb-amber)]">
          Sandbox script error: {scriptError}
        </p>
      ) : null}
    </div>
  );
}

export const intelligentUiRenderer: ActivityMessageRenderer<IntelligentUiContent> = {
  activityType: INTELLIGENT_UI_ACTIVITY_TYPE,
  content: IntelligentUiContentSchema,
  render: IntelligentUiActivityView,
};
