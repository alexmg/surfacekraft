"use client";

import { useEffect, useMemo, useState } from "react";
import { Check, ChevronDown, Copy, ExternalLink } from "lucide-react";
import { useMode } from "@/components/app/providers";
import { modelLabel } from "@/lib/model-options";
import { cn } from "@/lib/utils";
import { nodeElements } from "@/lib/node-rects";
import { latestComponents, runStore, useRunStore } from "@/lib/run-store";
import type {
  RunRecord,
  SpanStageSummary,
  SurfaceRecord,
} from "@/lib/run-store";
import { focusRing } from "./composer";
import { kChars } from "./lines";

/* ───────────────────────── measured parts ───────────────────────── */

type Rect = { x: number; y: number; w: number; h: number };
type Part = {
  id: string;
  type: string;
  state: "pending" | "streaming" | "ok";
  rect?: Rect;
};

const CONTAINERS = new Set([
  "Column",
  "Row",
  "Grid",
  "Card",
  "Section",
  "List",
  "Tabs",
]);

/**
 * Reads real DOM rects for the A2UI nodes of a surface (see `nodeElements`),
 * relative to the surface host. Polls while a run is building, settles once
 * it is done.
 */
function useMeasuredRects(surfaceKey: string | null, live: boolean) {
  const [rects, setRects] = useState<{
    root: Rect | null;
    byId: Record<string, Rect>;
  }>({ root: null, byId: {} });
  useEffect(() => {
    if (!surfaceKey) return;
    let raf = 0;
    let timer: ReturnType<typeof setInterval> | null = null;
    const measure = () => {
      const host = document.querySelector(
        `[data-surface-key="${CSS.escape(surfaceKey)}"]`,
      );
      const ops = runStore.get().surfaces[surfaceKey]?.ops;
      if (!host || !ops) return;
      const r0 = host.getBoundingClientRect();
      const byId: Record<string, Rect> = {};
      for (const [id, n] of nodeElements(host, ops)) {
        const el = n.firstElementChild as HTMLElement | null;
        if (!el) continue;
        const r = el.getBoundingClientRect();
        byId[id] = {
          x: Math.round(r.left - r0.left),
          y: Math.round(r.top - r0.top),
          w: Math.round(r.width),
          h: Math.round(r.height),
        };
      }
      setRects({
        root: { x: 0, y: 0, w: Math.round(r0.width), h: Math.round(r0.height) },
        byId,
      });
    };
    raf = requestAnimationFrame(measure);
    if (live) timer = setInterval(measure, 160);
    const settle = setTimeout(measure, 700);
    return () => {
      cancelAnimationFrame(raf);
      if (timer) clearInterval(timer);
      clearTimeout(settle);
    };
  }, [surfaceKey, live]);
  return rects;
}

function partsOf(
  surface: SurfaceRecord | undefined,
  run: RunRecord | undefined,
  rects: Record<string, Rect>,
): Part[] {
  if (!surface) return [];
  return latestComponents(surface.ops).map((c) => {
    const blue = c.component === "Blueprint";
    const of = blue ? String(c.of ?? "") : c.component;
    const state: Part["state"] = !blue
      ? "ok"
      : run?.status === "running" && run.openId === c.id
        ? "streaming"
        : "pending";
    return {
      id: c.id,
      type: of.startsWith("#") ? "pending" : of,
      state,
      rect: rects[c.id],
    };
  });
}

const pad = (n: number, w = 3) => String(Math.max(0, n)).padStart(w, "0");
const fmt = (ms: number | null | undefined) =>
  ms == null ? "..." : ms < 1000 ? `${ms} ms` : `${(ms / 1000).toFixed(2)} s`;

/**
 * Whether the chat is still painting the run's surface (its reveal runs on
 * after the agent's stream ends; see `data-build` in surface-renderer.tsx),
 * and, when this panel saw it finish, at what time since the prompt.
 */
function useChatPaint(run: RunRecord | undefined) {
  const [state, setState] = useState<{
    runId: string;
    painting: boolean;
    onScreenMs: number | null;
  } | null>(null);
  const runId = run?.id;
  const key = run?.surfaceKey ?? null;
  const ended = !!run && run.status !== "running";
  const startedAt = run?.startedAt ?? 0;
  useEffect(() => {
    if (!runId || !key || !ended) return;
    let saw = false;
    let ticks = 0;
    const check = () => {
      // Give up after 10 s rather than claim it is still painting.
      const painting =
        ++ticks < 100 &&
        document
          .querySelector(`[data-surface-key="${CSS.escape(key)}"]`)
          ?.getAttribute("data-build") === "building";
      if (painting) saw = true;
      setState({
        runId,
        painting,
        onScreenMs:
          !painting && saw ? Math.round(performance.now() - startedAt) : null,
      });
      return !painting;
    };
    if (check()) return;
    const timer = setInterval(() => check() && clearInterval(timer), 100);
    return () => clearInterval(timer);
  }, [runId, key, ended, startedAt]);
  return state?.runId === runId ? state : null;
}

const PATH_LABEL: Record<string, string> = {
  fixed: "Pre-built template",
  dynamic: "Composed by the model",
  text: "Text reply",
};
const STATUS_LABEL: Record<string, string> = {
  running: "building",
  done: "agent done",
  error: "failed",
};

/* ───────────────────────── the panel ───────────────────────── */

/**
 * `runId`: the run to show (the latest when left out). `null`: the answer on screen has no run in this
 * visit (it came back with the chat from an earlier one), so there are no timings to show.
 */
export function BuildPanel({ runId }: { runId?: string | null } = {}) {
  const runs = useRunStore((s) => s.runs);
  const run =
    runId === undefined
      ? runs[runs.length - 1]
      : runId
        ? runs.find((r) => r.id === runId)
        : undefined;
  const surfaceKey = run?.surfaceKey ?? null;
  const surface = useRunStore((s) =>
    surfaceKey ? s.surfaces[surfaceKey] : undefined,
  );
  const mcpApp = useRunStore((s) =>
    surfaceKey ? s.mcpApps[surfaceKey] : undefined,
  );
  const widget = useRunStore((s) =>
    surfaceKey ? s.widgets[surfaceKey] : undefined,
  );
  const effectiveProtocol =
    run?.resolvedProtocol ??
    (mcpApp
      ? "mcp-apps"
      : widget
        ? "intelligent-ui"
        : surface
          ? "a2ui"
          : run?.rail === "mcp-apps" || run?.rail === "intelligent-ui"
            ? run.rail
            : "a2ui");
  const hasA2uiComponents = Boolean(surface) || effectiveProtocol === "a2ui";
  const running = run?.status === "running";
  const { root, byId } = useMeasuredRects(surfaceKey, running);
  const parts = useMemo(
    () => partsOf(surface, run, byId),
    [surface, run, byId],
  );
  const done = parts.filter((p) => p.state === "ok").length;
  const [now, setNow] = useState(0);
  useEffect(() => {
    if (!running) return;
    const t = setInterval(() => setNow(performance.now()), 100);
    return () => clearInterval(t);
  }, [running]);
  const elapsed = run
    ? running
      ? Math.round(now - run.startedAt)
      : run.totalMs
    : null;
  const paint = useChatPaint(run);
  const painting = !running && !!paint?.painting;
  const [open, setOpen] = useState(true);
  useEffect(() => {
    if (running) setOpen(true);
    else if (run?.status === "done") {
      const t = setTimeout(() => setOpen(false), 1600);
      return () => clearTimeout(t);
    }
  }, [running, run?.status, run?.id]);

  if (!run) {
    return (
      <div className="flex h-full flex-col gap-5 px-5 py-4 max-[899px]:px-4">
        <Models />
        <div className="pg-dots flex h-[200px] flex-col items-center justify-center gap-2 rounded-[10px] border border-dashed border-[var(--pg-line)] text-center">
          <MatrixDots idle />
          <p className="font-display text-[15px] font-semibold text-foreground/90">
            {runId === null ? "No timings for this answer" : "No run yet"}
          </p>
          <p className="px-4 font-mono text-[13px] text-muted-foreground">
            {runId === null
              ? "timings are kept for runs since this page opened"
              : "timings and components show up here"}
          </p>
        </div>
      </div>
    );
  }

  return (
    <div className="wb-scroll flex h-full min-h-0 flex-col overflow-y-auto">
      <div className="@container flex-none space-y-3.5 border-b border-[var(--pg-line)] px-5 py-4 max-[899px]:px-4">
        <div className="flex items-start justify-between gap-3">
          <div className="min-w-0">
            <p className="truncate text-[15px] font-medium">{run.prompt}</p>
            <p className="mt-0.5 font-mono text-[12.5px] text-muted-foreground">
              {effectiveProtocol === "mcp-apps"
                ? mcpApp
                  ? `MCP App · ${mcpApp.content.serverName ?? mcpApp.content.serverId} · ${mcpApp.content.toolName}`
                  : "MCP Apps · SEP-1865"
                : effectiveProtocol === "intelligent-ui"
                  ? "Intelligent UI · sandboxed HTML/JS"
                  : run.path
                    ? `${PATH_LABEL[run.path] ?? run.path}${run.tool ? `, ${run.tool}` : ""}`
                    : "Picking a tool"}
            </p>
          </div>
          <span
            className={cn(
              "flex flex-none items-center gap-1.5 rounded-[6px] border px-2 py-1 font-mono text-[12px]",
              running || painting
                ? "border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]"
                : "border-[var(--pg-line)] text-muted-foreground",
            )}
          >
            {running || painting ? (
              <MatrixDots />
            ) : run.status === "done" ? (
              <SuccessCheck key={run.id} />
            ) : null}
            {painting ? "painting" : (STATUS_LABEL[run.status] ?? run.status)}
          </span>
        </div>
        <PathView run={run} protocol={effectiveProtocol} />
        <ProtocolTimelineCard run={run} />
        <div className="grid grid-cols-3 gap-2">
          <Metric
            label={effectiveProtocol === "mcp-apps" ? "App mounted" : "First frame"}
            value={fmt(run.firstFrameMs)}
            note={
              effectiveProtocol === "mcp-apps"
                ? "ui:// snapshot"
                : effectiveProtocol === "intelligent-ui"
                  ? "sandbox shell"
                  : "placeholder layout"
            }
          />
          <Metric
            label={effectiveProtocol === "mcp-apps" ? "Tool result" : "First content"}
            value={fmt(run.firstPaintMs)}
            note={
              effectiveProtocol === "mcp-apps"
                ? "iframe hydrated"
                : effectiveProtocol === "intelligent-ui"
                  ? "widget ready"
                  : "first real component"
            }
            accent={run.path}
          />
          <Metric
            label={running ? "Elapsed" : "Agent done"}
            value={fmt(elapsed)}
            note={
              running
                ? "since the prompt"
                : painting
                  ? "chat still painting"
                  : paint?.onScreenMs
                    ? `on screen at ${fmt(paint.onScreenMs)}`
                    : "agent's stream ended"
            }
          />
        </div>
        <ReasoningCard run={run} />
        <PayloadCard run={run} runs={runs} />
        <AttemptsCard run={run} />
        <ToolCallsCard run={run} />
        <SpansCard run={run} />
      </div>

      <div className="@container flex min-h-0 flex-1 flex-col">
        {hasA2uiComponents ? (
          <>
            <button
              type="button"
              onClick={() => setOpen((o) => !o)}
              className="flex flex-none items-center justify-between px-5 py-3 font-mono text-[12.5px] text-muted-foreground transition-colors hover:text-foreground focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-[var(--wb-violet-ring)] max-[899px]:px-4"
            >
              <span>
                Components written {pad(done, 2)}/{pad(parts.length, 2)}
              </span>
              <span className="flex items-center gap-1.5">
                {open ? "hide list" : "show list"}
                <ChevronDown
                  className={cn(
                    "size-3.5 transition-transform duration-300 motion-reduce:transition-none",
                    open && "rotate-180",
                  )}
                />
              </span>
            </button>
            <BlueprintMap root={root} parts={parts} />
            <div
              inert={!open || undefined}
              aria-hidden={!open || undefined}
              className={cn(
                "grid min-h-0 flex-1 transition-[grid-template-rows,opacity] duration-300 ease-[cubic-bezier(0.22,1,0.36,1)] motion-reduce:transition-opacity motion-reduce:duration-150",
                open ? "grid-rows-[1fr] opacity-100" : "grid-rows-[0fr] opacity-0",
              )}
            >
              <div className="flex min-h-0 flex-col overflow-hidden">
                <ol className="wb-scroll min-h-0 flex-1 overflow-y-auto px-5 pb-3 font-mono text-[12.5px] leading-[1.8] max-[899px]:px-4">
                  {parts.map((p) => {
                    const pct = Math.min(
                      99,
                      Math.max(10, Math.round((run.openChars / 360) * 100)),
                    );
                    return (
                      <li
                        key={p.id}
                        title={
                          p.rect
                            ? `${p.id} · ${p.type} (${p.rect.x},${p.rect.y} · ${p.rect.w}×${p.rect.h})`
                            : `${p.id} · ${p.type}`
                        }
                        className={cn(
                          "grid grid-cols-[minmax(0,1.15fr)_minmax(0,1fr)_auto] items-center gap-x-2.5 py-0.5 @[400px]:grid-cols-[minmax(0,1.1fr)_minmax(0,1fr)_72px_auto]",
                          p.state === "ok"
                            ? "text-foreground/85"
                            : "text-[var(--pg-faint)]",
                        )}
                      >
                        <span className="truncate font-medium">{p.id}</span>
                        <span
                          className={cn(
                            "truncate",
                            p.state === "streaming"
                              ? "text-[var(--wb-amber)]"
                              : "text-[var(--pg-dim)]",
                          )}
                        >
                          {p.type}
                        </span>
                        <span className="hidden text-right text-[11.5px] text-[var(--pg-dim)] tabular-nums @[400px]:block">
                          {p.rect ? `${p.rect.w}×${p.rect.h}` : "--×--"}
                        </span>
                        <span
                          className={cn(
                            "inline-flex items-center justify-end gap-1.5 text-[11.5px] tabular-nums",
                            p.state === "ok"
                              ? "text-[var(--pg-fixed)]"
                              : p.state === "streaming"
                                ? "text-[var(--wb-amber)]"
                                : "text-[var(--pg-faint)]",
                          )}
                        >
                          <span
                            aria-hidden
                            className={cn(
                              "size-1.5 flex-none rounded-full",
                              p.state === "ok"
                                ? "bg-[var(--pg-fixed)]"
                                : p.state === "streaming"
                                  ? "bg-[var(--wb-amber)] wb-pulse"
                                  : "bg-[var(--pg-faint)]",
                            )}
                          />
                          {p.state === "ok"
                            ? "ok"
                            : p.state === "streaming"
                              ? `${pct}%`
                              : "wait"}
                        </span>
                      </li>
                    );
                  })}
                </ol>
              </div>
            </div>
          </>
        ) : null}
        <div className="mt-auto flex flex-none flex-wrap items-center justify-between gap-x-4 gap-y-1 border-t border-[var(--pg-line)] px-5 py-3 font-mono text-[12.5px] text-muted-foreground tabular-nums max-[899px]:px-4">
          <span>
            {run.tps
              ? `${run.tps} tokens/s`
              : run.payload
                ? `${kChars(run.payload.outputChars)} characters written`
                : mcpApp
                  ? `${mcpApp.bridgeLog.length} JSON-RPC ${mcpApp.bridgeLog.length === 1 ? "frame" : "frames"}`
                  : run.path === "fixed"
                    ? "Template, nothing written"
                    : ""}
          </span>
          <span>
            {run.tokens
              ? `${run.tokens} tokens`
              : hasA2uiComponents
                ? `${parts.length} components`
                : effectiveProtocol === "mcp-apps"
                  ? "sandboxed iframe"
                  : effectiveProtocol === "intelligent-ui"
                    ? "sandboxed widget"
                    : "plain text"}
          </span>
          <span>
            {running
              ? `Building ${fmt(elapsed)}`
              : painting
                ? "Chat still painting"
                : `${run.status === "done" ? "Agent done" : (STATUS_LABEL[run.status] ?? run.status)} ${fmt(elapsed)}`}
          </span>
        </div>
        <div className="flex-none border-t border-[var(--pg-line)] px-5 py-3.5 max-[899px]:px-4">
          <Models run={run} protocol={effectiveProtocol} />
        </div>
      </div>
    </div>
  );
}

/* ───────────────────────── pieces ───────────────────────── */

/** One timing. `note` says what it measures. */
function Metric({
  label,
  value,
  note,
  accent,
}: {
  label: string;
  value: string;
  note: string;
  accent?: string | null;
}) {
  return (
    <div className="min-w-0 rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3.5 py-2.5">
      <div className="text-[12.5px] text-muted-foreground">{label}</div>
      <div
        className="mt-1 whitespace-nowrap font-mono text-[18px] font-medium leading-none tabular-nums @[400px]:text-[22px]"
        style={{
          color:
            accent === "fixed"
              ? "var(--pg-fixed)"
              : accent === "dynamic"
                ? "var(--pg-dynamic)"
                : undefined,
        }}
      >
        {value}
      </div>
      <div className="mt-1.5 text-[11.5px] leading-snug text-[var(--pg-faint)]">
        {note}
      </div>
    </div>
  );
}

function PathView({
  run,
  protocol,
}: {
  run: RunRecord;
  protocol: string;
}) {
  const at = (pred: (label: string, kind: string) => boolean) =>
    run.events.find((e) => pred(e.label, e.kind))?.t ?? null;
  const routed = at((_l, k) => k === "route" || k === "tool");
  const lane = run.path;
  const steps: Array<{
    label: string;
    ms: number | null;
    on: boolean;
    tone?: "fixed" | "dynamic";
  }> =
    protocol === "mcp-apps"
      ? [
          { label: "Route", ms: routed, on: routed != null },
          {
            label: "MCP App",
            ms: at((_l, k) => k === "mcp-app"),
            on: at((_l, k) => k === "mcp-app") != null,
            tone: "fixed",
          },
          {
            label: "Tool result",
            ms: run.firstPaintMs,
            on: run.firstPaintMs != null,
            tone: "fixed",
          },
          { label: "Done", ms: run.totalMs, on: run.totalMs != null },
        ]
      : protocol === "intelligent-ui"
        ? [
            { label: "Route", ms: routed, on: routed != null },
            {
              label: "Sandbox HTML",
              ms: run.firstFrameMs,
              on: run.firstFrameMs != null,
              tone: "dynamic",
            },
            {
              label: "Hydrate",
              ms: run.firstPaintMs,
              on: run.firstPaintMs != null,
              tone: "dynamic",
            },
            { label: "Done", ms: run.totalMs, on: run.totalMs != null },
          ]
        : protocol === "text"
          ? [
              { label: "Route", ms: routed, on: routed != null },
              {
                label: "Reply",
                ms: run.totalMs,
                on: run.totalMs != null,
              },
            ]
          : [
              { label: "Pick a tool", ms: routed, on: routed != null },
              lane === "fixed"
                ? {
                    label: "Template",
                    ms: at((_l, k) => k === "skeleton"),
                    on: true,
                    tone: "fixed",
                  }
                : {
                    label: "Write the UI",
                    ms: at((_l, k) => k === "compose"),
                    on: lane === "dynamic",
                    tone: "dynamic",
                  },
              lane === "fixed"
                ? {
                    label: "Fill in data",
                    ms: run.firstPaintMs,
                    on: run.firstPaintMs != null,
                    tone: "fixed",
                  }
                : {
                    label: "Validate",
                    ms: at((_l, k) => k === "validate"),
                    on: at((_l, k) => k === "validate") != null,
                    tone: "dynamic",
                  },
              { label: "Agent done", ms: run.totalMs, on: run.totalMs != null },
            ];
  return (
    // Four steps in a row when the panel has room, two by two in a phone drawer.
    <ol className="grid grid-cols-2 gap-1.5 @[400px]:flex @[400px]:items-center">
      {steps.map((s, i) => (
        <li key={i} className="flex min-w-0 flex-1 items-center gap-1.5">
          <span
            className={cn(
              "flex min-w-0 flex-1 flex-col rounded-[6px] border px-2.5 py-2 transition-colors duration-300",
              s.on
                ? "border-[var(--pg-line)]"
                : "border-dashed border-[var(--pg-line)]",
            )}
            style={
              s.on
                ? {
                    background: `color-mix(in srgb, ${s.tone === "fixed" ? "var(--pg-fixed)" : s.tone === "dynamic" ? "var(--pg-dynamic)" : "var(--pg-text)"} 10%, transparent)`,
                  }
                : undefined
            }
          >
            <span
              className={cn(
                "truncate text-[13px] font-medium",
                !s.on && "text-muted-foreground",
              )}
            >
              {s.label}
            </span>
            <span className="font-mono text-[12.5px] tabular-nums text-muted-foreground">
              {s.ms != null ? fmt(s.ms) : "..."}
            </span>
          </span>
          {i < steps.length - 1 ? (
            <span className="hidden h-px w-2 flex-none bg-[var(--pg-line-strong)] @[400px]:block" />
          ) : null}
        </li>
      ))}
    </ol>
  );
}

/** Chronological protocol trace of what routed, executed, and painted during this run (`run.events`). */
function ProtocolTimelineCard({ run }: { run: RunRecord }) {
  const [showAll, setShowAll] = useState(false);
  // Keep high-signal protocol events by default; allow expanding all per-component op events on demand.
  const milestoneEvents = useMemo(
    () => run.events.filter((e) => e.kind !== "op"),
    [run.events],
  );
  const events = showAll ? run.events : milestoneEvents;
  if (!events.length) return null;

  const hiddenOpCount = run.events.length - milestoneEvents.length;

  return (
    <div
      data-protocol-timeline
      className="rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3.5 py-2.5"
    >
      <div className="mb-2 flex items-center justify-between gap-2">
        <span className="text-[12px] font-medium text-foreground">
          Protocol timeline
        </span>
        <div className="flex items-center gap-2 font-mono text-[11px] text-[var(--pg-dim)]">
          <span className="tabular-nums">
            {events.length} {events.length === 1 ? "event" : "events"}
          </span>
          {hiddenOpCount > 0 ? (
            <button
              type="button"
              onClick={() => setShowAll((v) => !v)}
              className={cn(
                "rounded-[4px] border border-[var(--pg-line)] px-1.5 py-0.5 text-[10.5px] text-foreground transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--pg-raised)]",
                focusRing,
              )}
            >
              {showAll ? "Milestones" : `+${hiddenOpCount} ops`}
            </button>
          ) : null}
        </div>
      </div>
      <ol className="wb-scroll max-h-48 space-y-1.5 overflow-y-auto font-mono text-[11.5px]">
        {events.map((e, idx) => (
          <li
            key={`${e.t}-${e.kind}-${idx}`}
            className="grid grid-cols-[54px_minmax(0,1fr)] items-baseline gap-2"
          >
            <span className="text-right text-[11px] text-[var(--pg-faint)] tabular-nums">
              +{fmt(e.t)}
            </span>
            <div className="min-w-0">
              <span
                className={cn(
                  "mr-1.5 inline-block rounded-[4px] border px-1 py-0 text-[10px]",
                  e.tone === "error"
                    ? "border-red-500/40 bg-red-500/10 text-[var(--wb-red)]"
                    : e.tone === "paint" || e.tone === "fixed"
                      ? "border-[var(--pg-fixed)]/40 bg-[var(--pg-fixed)]/10 text-[var(--pg-fixed)]"
                      : e.tone === "data"
                        ? "border-[var(--wb-blue-line)] bg-[var(--wb-blue-wash)] text-[var(--wb-blue)]"
                        : e.tone === "dynamic"
                          ? "border-[var(--wb-violet-line)] bg-[var(--wb-violet-wash)] text-[var(--wb-violet)]"
                          : "border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-dim)]",
                )}
              >
                {e.kind}
              </span>
              <span className="font-medium text-foreground/90">{e.label}</span>
              {e.detail ? (
                <span className="ml-1.5 break-all text-[var(--pg-dim)]">
                  {e.detail}
                </span>
              ) : null}
            </div>
          </li>
        ))}
      </ol>
    </div>
  );
}

/** An architectural-grid canvas with every part drawn as its measured rectangle, scaled to fit. */
function BlueprintMap({ root, parts }: { root: Rect | null; parts: Part[] }) {
  const W = 452;
  const H = 210;
  if (!root || !root.w)
    return (
      <div className="mx-5 mb-3 h-[210px] flex-none rounded-[8px] border border-dashed border-[var(--pg-line)] pg-dots max-[899px]:mx-4" />
    );
  const s = Math.min((W - 24) / root.w, (H - 24) / Math.max(root.h, 1));
  const ox = (W - root.w * s) / 2;
  const oy = 12;
  return (
    <div
      className="pg-dots relative mx-5 mb-3 flex-none overflow-hidden rounded-[8px] border border-[var(--pg-line)] max-[899px]:mx-4"
      style={{ height: H }}
    >
      <svg viewBox={`0 0 ${W} ${H}`} className="absolute inset-0 size-full">
        <rect
          x={ox}
          y={oy}
          width={root.w * s}
          height={root.h * s}
          rx={6}
          fill="none"
          stroke="var(--gen-line)"
          strokeDasharray="2 3"
        />
        <text
          x={ox}
          y={oy - 3}
          className="fill-[var(--pg-faint)] font-mono text-[8px]"
        >
          {root.w}×{root.h}
        </text>
        {parts.map((p) => {
          if (!p.rect || !p.rect.w || CONTAINERS.has(p.type)) return null;
          const x = ox + p.rect.x * s;
          const y = oy + p.rect.y * s;
          const w = p.rect.w * s;
          const h = Math.max(2, p.rect.h * s);
          const color =
            p.state === "ok"
              ? "var(--pg-fixed)"
              : p.state === "streaming"
                ? "var(--pg-dynamic)"
                : "var(--gen-line)";
          return (
            <g key={p.id} className="pg-map-part t-skel-in">
              <rect
                x={x}
                y={y}
                width={w}
                height={h}
                rx={3}
                fill={
                  p.state === "ok"
                    ? "color-mix(in srgb, var(--pg-fixed) 10%, transparent)"
                    : "none"
                }
                stroke={color}
                strokeDasharray={p.state === "ok" ? undefined : "2 2"}
                strokeWidth={0.8}
              />
              {w > 60 && h > 14 ? (
                <text
                  x={x + 4}
                  y={y + 9}
                  className="font-mono text-[7px]"
                  fill={color}
                >
                  {p.type} {p.rect.w}×{p.rect.h}
                </text>
              ) : null}
            </g>
          );
        })}
      </svg>
    </div>
  );
}

/** The models, protocol, format, and validation policy of the run, or of the next run before there is one. */
function Models({ run, protocol }: { run?: RunRecord; protocol?: string }) {
  const { rail, model, format, validationMode, models } = useMode();
  const activeProtocol =
    protocol ??
    run?.resolvedProtocol ??
    (run?.rail && run.rail !== "auto" ? run.rail : rail);

  const protocolLabel =
    activeProtocol === "mcp-apps"
      ? "MCP Apps · SEP-1865"
      : activeProtocol === "intelligent-ui"
        ? "Intelligent UI"
        : activeProtocol === "text"
          ? "Text"
          : activeProtocol === "auto"
            ? "Auto Route"
            : "A2UI 1.0";

  const isA2ui = activeProtocol === "a2ui";

  const baseChips: Array<{ label: string; strict?: boolean }> = run?.router
    ? run.path === "fixed"
      ? [
          { label: `picks the tool: ${run.router}` },
          { label: "pre-built template" },
        ]
      : run.composer && run.router !== run.composer
        ? [
            { label: `picks the tool: ${modelLabel(run.router, models)}` },
            { label: `writes the UI: ${modelLabel(run.composer, models)}` },
            ...(isA2ui
              ? [{ label: run.format === "json" ? "A2UI JSON" : "A2UI Express" }]
              : []),
          ]
        : [
            {
              label: `model: ${modelLabel(run.composer ?? run.model, models)}`,
            },
            ...(isA2ui
              ? [{ label: run.format === "json" ? "A2UI JSON" : "A2UI Express" }]
              : []),
          ]
    : [
        { label: modelLabel(run?.model ?? model, models) || "Surfacekraft" },
        ...(isA2ui
          ? [{ label: (run?.format ?? format) === "json" ? "A2UI JSON" : "A2UI Express" }]
          : []),
      ];

  const policyChip: { label: string; strict?: boolean } | null = !isA2ui
    ? null
    : run
      ? run.strict === true || run.validationMode === "strict"
        ? { label: "Strict validation", strict: true }
        : run.strict === false || run.validationMode === "repair"
          ? { label: "Repair & fallback" }
          : null
      : {
          label:
            validationMode === "strict"
              ? "Strict validation"
              : "Repair & fallback",
          strict: validationMode === "strict",
        };

  const routeChip =
    run?.rail === "auto" && run.resolvedProtocol
      ? { label: `Auto → ${protocolLabel}` }
      : { label: protocolLabel };

  const chips: Array<{ label: string; strict?: boolean }> = [
    routeChip,
    ...baseChips,
    ...(policyChip ? [policyChip] : []),
  ];

  return (
    <div
      data-monitor-meta
      className="flex flex-wrap items-center gap-1.5 font-mono text-[12px] text-muted-foreground"
    >
      {chips.map((c) => (
        <span
          key={c.label}
          data-policy-chip={c.strict ? "strict" : undefined}
          className={cn(
            "rounded-[4px] border px-1.5 py-0.5",
            c.strict
              ? "border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]"
              : "border-[var(--pg-line)] bg-[var(--pg-panel)]",
          )}
        >
          {c.label}
        </span>
      ))}
    </div>
  );
}

function ReasoningCard({ run }: { run: RunRecord }) {
  const r = run.reasoning;
  const [expanded, setExpanded] = useState(false);
  if (!r || (!r.text && r.encryptedCount === 0)) return null;

  const duration =
    r.tStart != null && r.tEnd != null ? fmt(Math.max(0, r.tEnd - r.tStart)) : null;

  const isOpen = expanded || r.active;

  return (
    <div
      data-reasoning
      className="rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3.5 py-2.5"
    >
      <button
        type="button"
        aria-expanded={isOpen}
        onClick={() => setExpanded((v) => !v)}
        className={cn(
          "flex w-full items-center justify-between gap-2 rounded-[4px] text-left text-[12px]",
          focusRing,
        )}
      >
        <span className="flex items-center gap-2 font-medium text-foreground">
          {r.active ? (
            <span
              className="size-1.5 rounded-full bg-[var(--wb-amber)]"
              aria-hidden
            />
          ) : null}
          {r.active ? "Thinking…" : "Reasoning"}
          {r.encryptedCount > 0 ? (
            <span className="rounded-[4px] border border-[var(--pg-line)] px-1.5 py-0 font-mono text-[10.5px] font-normal text-[var(--pg-dim)]">
              {r.encryptedCount} encrypted
            </span>
          ) : null}
        </span>
        <span className="flex items-center gap-1.5 font-mono text-[11.5px] tabular-nums text-[var(--pg-dim)]">
          {r.text ? <span>{kChars(r.text.length)} ch</span> : null}
          {duration ? <span>· {duration}</span> : null}
          {r.text ? (
            <ChevronDown
              className={cn(
                "size-3.5 transition-transform duration-200 motion-reduce:transition-none",
                isOpen && "rotate-180",
              )}
              aria-hidden
            />
          ) : null}
        </span>
      </button>
      {r.text ? (
        <div
          className="wb-disclosure"
          data-open={isOpen || undefined}
          inert={!isOpen || undefined}
          aria-hidden={!isOpen || undefined}
        >
          <div>
            <div className="pt-2">
              <pre className="wb-scroll max-h-48 overflow-y-auto whitespace-pre-wrap break-words rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] p-2.5 font-mono text-[11.5px] leading-relaxed text-muted-foreground">
                {r.text}
              </pre>
            </div>
          </div>
        </div>
      ) : null}
    </div>
  );
}

/**
 * What the surface cost to write: the same surface in Express and in JSON
 * (whichever the model wrote, the other is computed), what went on the wire
 * after macros expanded, and the composed runs so far side by side.
 */
function PayloadCard({ run, runs }: { run: RunRecord; runs: RunRecord[] }) {
  const { models } = useMode();
  const p = run.payload;
  const history = runs.filter((r) => r.payload).slice(-5);
  if (!p) return null;
  const max = Math.max(p.expressChars, p.jsonChars, 1);
  // Measured on this surface: the same components written both ways.
  const ratio =
    p.expressChars && p.jsonChars ? p.jsonChars / p.expressChars : null;
  const compare =
    ratio == null
      ? null
      : ratio >= 1.05
        ? `${ratio.toFixed(1)}x smaller in Express`
        : ratio <= 0.95
          ? `${(1 / ratio).toFixed(1)}x larger in Express`
          : "about the same size";
  const bars: Array<["express" | "json", string, number]> = [
    ["express", "Express", p.expressChars],
    ["json", "JSON", p.jsonChars],
  ];
  return (
    <div
      data-payload
      className="space-y-2.5 rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3.5 py-3"
    >
      <div className="flex items-baseline justify-between gap-2 text-[12.5px] text-muted-foreground">
        <span>
          Payload, written as{" "}
          <span className="text-foreground">
            {p.format === "express" ? "Express" : "JSON"}
          </span>
        </span>
        {compare ? (
          <span className="font-mono text-foreground">{compare}</span>
        ) : null}
      </div>
      <div className="space-y-1.5">
        {bars.map(([id, label, n]) => (
          <div
            key={id}
            className="grid grid-cols-[64px_minmax(0,1fr)_56px] items-center gap-2 font-mono text-[12px]"
          >
            <span
              className={cn(
                p.format === id ? "text-foreground" : "text-muted-foreground",
              )}
            >
              {label}
            </span>
            <span className="h-2 overflow-hidden rounded-[2px] bg-[var(--pg-line)]">
              <span
                className="block h-full rounded-[2px] transition-[width] duration-500"
                style={{
                  width: `${(n / max) * 100}%`,
                  background:
                    p.format === id
                      ? "var(--pg-dynamic)"
                      : "color-mix(in srgb, var(--pg-text) 30%, transparent)",
                }}
              />
            </span>
            <span className="text-right tabular-nums text-muted-foreground">
              {n ? `${kChars(n)} ch` : "n/a"}
            </span>
          </div>
        ))}
      </div>
      <div className="flex flex-wrap gap-x-3 gap-y-1 font-mono text-[12px] text-muted-foreground">
        <span>composed in {fmt(p.composeMs)}</span>
        {p.firstTokenMs != null ? (
          <span>first token {fmt(p.firstTokenMs)}</span>
        ) : null}
        {p.macros ? (
          <span>
            {p.macros} macro{p.macros > 1 ? "s" : ""}, {kChars(p.wireChars)} ch
            on the wire
          </span>
        ) : null}
        {p.retries ? (
          <span className="text-[var(--wb-amber)]">
            {p.retries} {p.retries === 1 ? "retry" : "retries"}
          </span>
        ) : null}
        {p.usedFallback ? (
          <span className="text-[var(--wb-amber)]">Express → JSON fallback</span>
        ) : null}
      </div>
      {history.length > 1 ? (
        <div className="border-t border-[var(--pg-line)] pt-2">
          <table
            className="w-full table-fixed font-mono text-[12px] text-muted-foreground"
            data-payload-runs
          >
            <caption className="sr-only">
              Composed runs so far, newest last
            </caption>
            <thead>
              <tr className="border-b border-[var(--pg-line)] text-left text-[11px] text-[var(--pg-faint)]">
                <th scope="col" className="pb-1.5 pr-3 font-normal">
                  Run
                </th>
                <th scope="col" className="w-[62px] pb-1.5 pr-2 text-right font-normal">
                  Size
                </th>
                <th scope="col" className="w-[62px] pb-1.5 text-right font-normal">
                  Took
                </th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[var(--pg-line)]/60">
              {history.map((r) => {
                const formatText =
                  r.payload!.format === "express" ? "Express" : "JSON";
                const modelText = modelLabel(r.model, models);
                const subline = modelText
                  ? `${formatText} · ${modelText}`
                  : formatText;
                return (
                  <tr
                    key={r.id}
                    className={cn(r.id === run.id && "text-foreground")}
                  >
                    <td className="py-1.5 pr-3 align-top" title={`${r.prompt} (${subline})`}>
                      <div className="truncate font-sans text-[12.5px] leading-snug">
                        {r.prompt}
                      </div>
                      <div className="truncate text-[10.5px] leading-tight text-[var(--pg-dim)]">
                        {subline}
                      </div>
                    </td>
                    <td className="whitespace-nowrap py-1.5 pr-2 text-right align-top tabular-nums">
                      {kChars(r.payload!.outputChars)} ch
                    </td>
                    <td className="whitespace-nowrap py-1.5 text-right align-top tabular-nums">
                      {fmt(r.payload!.composeMs)}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      ) : null}
    </div>
  );
}

/**
 * Per-attempt validation and Express -> DirectJson fallback diagnostics from
 * `A2uiChatClient` + `A2uiValidator` lifecycle events.
 */
function AttemptsCard({ run }: { run: RunRecord }) {
  const attempts = run.attemptList ?? [];
  const [expanded, setExpanded] = useState(false);
  if (attempts.length === 0) return null;

  const isStrict = run.strict === true || run.validationMode === "strict";
  const isRepair = run.strict === false || run.validationMode === "repair";
  const policyLabel = isStrict ? "Strict" : isRepair ? "Repair" : null;
  const hasIssues =
    attempts.length > 1 ||
    attempts.some((a) => a.status === "failed" || a.isFallback);
  const latest = attempts[attempts.length - 1];

  if (!hasIssues && !expanded) {
    return (
      <div
        data-attempts
        className="flex items-center justify-between gap-2 rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3.5 py-2 font-mono text-[12px] text-muted-foreground"
      >
        <span className="flex min-w-0 items-center gap-2">
          <span
            className={cn(
              "size-1.5 flex-none rounded-full",
              latest.status === "succeeded"
                ? "bg-[var(--pg-fixed)]"
                : "bg-[var(--pg-dynamic)]",
            )}
            aria-hidden
          />
          <span className="truncate">
            Attempt {latest.attempt} ·{" "}
            {latest.format === "express" ? "Express" : "DirectJson"} ·{" "}
            {latest.status === "succeeded" ? "Validated" : "Validating"}
          </span>
          {policyLabel ? (
            <span
              data-attempts-policy={isStrict ? "strict" : "repair"}
              className={cn(
                "flex-none rounded-[4px] border px-1.5 py-0 text-[10.5px]",
                isStrict
                  ? "border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]"
                  : "border-[var(--pg-line)] text-[var(--pg-dim)]",
              )}
            >
              {policyLabel}
            </span>
          ) : null}
        </span>
        <span className="flex-none tabular-nums text-[var(--pg-faint)]">
          {latest.tEnd != null
            ? fmt(Math.max(0, latest.tEnd - latest.tStart))
            : "..."}
        </span>
      </div>
    );
  }

  return (
    <div
      data-attempts
      className="space-y-2 rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3.5 py-2.5"
    >
      <div className="flex flex-wrap items-center justify-between gap-2 text-[12px]">
        <span className="flex items-center gap-2 font-medium text-foreground">
          <span>Attempts &amp; validation</span>
          {policyLabel ? (
            <span
              data-attempts-policy={isStrict ? "strict" : "repair"}
              className={cn(
                "rounded-[4px] border px-1.5 py-0 font-mono text-[10.5px] font-normal",
                isStrict
                  ? "border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]"
                  : "border-[var(--pg-line)] text-[var(--pg-dim)]",
              )}
            >
              {isStrict ? "Strict · 0 retries, no fallback" : "Repair & fallback"}
            </span>
          ) : null}
        </span>
        <span className="font-mono text-[11.5px] tabular-nums text-[var(--pg-dim)]">
          {attempts.length} {attempts.length === 1 ? "attempt" : "attempts"}
        </span>
      </div>
      <ol className="wb-scroll max-h-40 space-y-2 overflow-y-auto pr-1">
        {attempts.map((a, idx) => {
          const duration =
            a.tEnd != null ? fmt(Math.max(0, a.tEnd - a.tStart)) : "...";
          return (
            <li
              key={`${a.attempt}-${idx}`}
              className={cn(
                "rounded-[6px] border px-2.5 py-2 font-mono text-[11.5px]",
                a.status === "failed"
                  ? "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)]"
                  : "border-[var(--pg-line)] bg-[var(--pg-surface)]",
              )}
            >
              <div className="flex flex-wrap items-center justify-between gap-1.5">
                <div className="flex items-center gap-1.5">
                  <span className="font-semibold text-foreground">
                    #{a.attempt}
                  </span>
                  <span className="rounded-[4px] border border-[var(--pg-line)] px-1.5 py-0 text-[10.5px] text-muted-foreground">
                    {a.format === "express" ? "Express" : "DirectJson"}
                  </span>
                  {a.attempt > 1 && !a.isFallback ? (
                    <span className="rounded-[4px] bg-[var(--wb-amber-wash)] px-1.5 py-0 text-[10.5px] text-[var(--wb-amber)]">
                      retry
                    </span>
                  ) : null}
                  {a.isFallback ? (
                    <span className="rounded-[4px] bg-[var(--wb-amber-wash)] px-1.5 py-0 text-[10.5px] text-[var(--wb-amber)]">
                      fallback
                    </span>
                  ) : null}
                </div>
                <span
                  className={cn(
                    "tabular-nums",
                    a.status === "succeeded"
                      ? "text-[var(--pg-fixed)]"
                      : a.status === "failed"
                        ? "text-[var(--wb-red)]"
                        : "text-[var(--pg-dim)]",
                  )}
                >
                  {a.status === "succeeded"
                    ? `passed · ${duration}`
                    : a.status === "failed"
                      ? `failed · ${duration}`
                      : "running…"}
                </span>
              </div>
              {a.error ? (
                <p className="mt-1.5 whitespace-pre-wrap break-words text-[11px] leading-snug text-[var(--wb-red)]">
                  {a.error}
                </p>
              ) : null}
              {a.fallbackTo === "json" ? (
                <p className="mt-1 text-[11px] text-[var(--wb-amber)]">
                  Falling back to DirectJson…
                </p>
              ) : null}
            </li>
          );
        })}
      </ol>
      {isStrict && latest.status === "failed" ? (
        <p className="font-mono text-[11px] leading-snug text-[var(--wb-amber)]">
          Strict mode active: stopped on first validation error without retries or JSON fallback.
        </p>
      ) : null}
      {!hasIssues ? (
        <button
          type="button"
          onClick={() => setExpanded(false)}
          className={cn(
            "rounded-[4px] font-mono text-[11px] text-[var(--pg-dim)] hover:text-foreground",
            focusRing,
          )}
        >
          Collapse
        </button>
      ) : null}
    </div>
  );
}

function fmtSpanMs(ms: number) {
  if (ms > 0 && ms < 0.01) return "< 0.01 ms";
  if (ms < 10) return `${ms.toFixed(2)} ms`;
  if (ms < 1000) return `${ms.toFixed(1)} ms`;
  return `${(ms / 1000).toFixed(2)} s`;
}

function shortTraceId(traceId: string) {
  return traceId.length > 16
    ? `${traceId.slice(0, 8)}…${traceId.slice(-8)}`
    : traceId;
}

function ToolCallsCard({ run }: { run: RunRecord }) {
  const calls = run.toolCalls ?? [];
  if (calls.length === 0) return null;

  return (
    <div
      data-tool-calls
      className="space-y-2 rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3.5 py-2.5"
    >
      <div className="flex items-center justify-between gap-2 text-[12px]">
        <span className="font-medium text-foreground">Tool calls</span>
        <span className="font-mono text-[11.5px] tabular-nums text-[var(--pg-dim)]">
          {calls.length} {calls.length === 1 ? "call" : "calls"}
        </span>
      </div>
      <ol className="wb-scroll max-h-48 space-y-1.5 overflow-y-auto pr-1">
        {calls.map((c, idx) => {
          const duration =
            c.durationMs ??
            (c.tEnd != null ? Math.max(0, c.tEnd - c.tStart) : null);
          return (
            <li
              key={`${c.callId}-${idx}`}
              className={cn(
                "rounded-[6px] border px-2.5 py-1.5 font-mono text-[11.5px]",
                c.status === "failed"
                  ? "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)]"
                  : "border-[var(--pg-line)] bg-[var(--pg-surface)]",
              )}
            >
              <div className="flex items-center justify-between gap-2">
                <span className="flex min-w-0 items-center gap-1.5">
                  <span className="truncate font-semibold text-foreground">
                    {c.tool}
                  </span>
                  {c.serverName ? (
                    <span className="flex-none rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-1.5 py-0 text-[10px] font-normal text-[var(--pg-dim)]">
                      {c.serverName}
                    </span>
                  ) : null}
                </span>
                <span
                  className={cn(
                    "flex-none tabular-nums",
                    c.status === "succeeded"
                      ? "text-[var(--pg-fixed)]"
                      : c.status === "failed"
                        ? "text-[var(--wb-red)]"
                        : "text-[var(--pg-dynamic)]",
                  )}
                >
                  {c.status === "running"
                    ? "running…"
                    : `${c.status} · ${fmt(duration)}`}
                </span>
              </div>
              {c.args ? (
                <p className="mt-0.5 truncate text-[11px] text-[var(--pg-dim)]">
                  {c.args}
                </p>
              ) : null}
              {c.error ? (
                <p className="mt-1 whitespace-pre-wrap break-words text-[11px] leading-snug text-[var(--wb-red)]">
                  {c.error}
                </p>
              ) : null}
            </li>
          );
        })}
      </ol>
    </div>
  );
}

/**
 * Per-stage `A2uiDiagnostics` ActivitySource span timings (`a2ui.stream`,
 * `a2ui.parse`, `a2ui.validate`, `a2ui.macro.expand`, `a2ui.decompile`, etc.),
 * current OpenTelemetry `TraceId`, and optional Aspire Dashboard trace link.
 */
function SpansCard({ run }: { run: RunRecord }) {
  const [copiedId, setCopiedId] = useState<string | null>(null);
  const traceId = run.traceId;
  const traceUrl = run.traceUrl;
  const spans = run.spans;
  const copied = !!traceId && copiedId === traceId;

  useEffect(() => {
    if (!copiedId) return;
    const t = setTimeout(() => setCopiedId(null), 1600);
    return () => clearTimeout(t);
  }, [copiedId]);

  if (!traceId && spans.length === 0) return null;

  const hasMcpSpan = spans.some((s) => s.name.startsWith("mcp."));
  const stageSpans: SpanStageSummary[] = [];
  let chatSpan: SpanStageSummary | null = null;
  for (const s of spans) {
    if (s.name === "a2ui.chat") {
      chatSpan = s;
    } else {
      stageSpans.push(s);
    }
  }

  const bars = stageSpans.length > 0 ? stageSpans : spans;
  const maxStageMs = Math.max(...bars.map((s) => s.durationMs), 0.01);

  const copyTraceId = async () => {
    if (!traceId) return;
    try {
      await navigator.clipboard.writeText(traceId);
      setCopiedId(traceId);
    } catch {}
  };

  return (
    <div
      data-spans
      data-trace-id={traceId ?? undefined}
      className="space-y-2 rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3.5 py-2.5"
    >
      <div className="flex flex-wrap items-center justify-between gap-2 text-[12px]">
        <div className="flex items-center gap-1.5">
          <span className="font-medium text-foreground">Server spans</span>
          <span className="rounded-[4px] border border-[var(--pg-line)] px-1.5 py-0 font-mono text-[10.5px] text-[var(--pg-dim)]">
            Surfacekraft.A2ui.AgentSdk
          </span>
          {hasMcpSpan ? (
            <span className="rounded-[4px] border border-[var(--pg-line)] px-1.5 py-0 font-mono text-[10.5px] text-[var(--pg-fixed)]">
              MCP
            </span>
          ) : null}
        </div>
        <div className="flex flex-wrap items-center gap-1.5 font-mono text-[11px]">
          {traceId ? (
            <button
              type="button"
              onClick={copyTraceId}
              title={`TraceId: ${traceId} (click to copy)`}
              aria-label={`Copy trace ID ${traceId}`}
              className={cn(
                "inline-flex items-center gap-1 rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0.5 text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground",
                focusRing,
              )}
            >
              <span className="tabular-nums">{shortTraceId(traceId)}</span>
              {copied ? (
                <Check
                  className="size-3 text-[var(--pg-fixed)]"
                  aria-hidden
                />
              ) : (
                <Copy className="size-3" aria-hidden />
              )}
            </button>
          ) : null}
          {traceUrl ? (
            <a
              href={traceUrl}
              target="_blank"
              rel="noopener noreferrer"
              data-aspire-trace-link
              title="Open trace in Aspire Dashboard"
              className={cn(
                "inline-flex items-center gap-1 rounded-[4px] border border-[var(--pg-line)] px-1.5 py-0.5 text-[var(--wb-blue)] transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--wb-blue-wash)]",
                focusRing,
              )}
            >
              <span>Aspire Trace</span>
              <ExternalLink className="size-3" aria-hidden />
            </a>
          ) : null}
        </div>
      </div>

      {bars.length > 0 ? (
        <ul className="space-y-1.5">
          {bars.map((s) => {
            const pct = Math.min(100, (s.durationMs / maxStageMs) * 100);
            const hasErrors = (s.errors ?? 0) > 0;
            const detailTitle = [
              `${s.name}: ${s.durationMs.toFixed(2)} ms total`,
              `${s.count}×`,
              s.maxMs != null && s.count > 1
                ? `max ${s.maxMs.toFixed(2)} ms`
                : null,
              hasErrors ? `${s.errors} error(s)` : null,
            ]
              .filter(Boolean)
              .join(" · ");

            return (
              <li
                key={s.name}
                title={detailTitle}
                className="grid grid-cols-[minmax(96px,46%)_minmax(0,1fr)_64px] items-center gap-2 font-mono text-[11.5px]"
              >
                <span className="flex min-w-0 items-center gap-1 truncate text-foreground/85">
                  <span className="truncate">{s.name}</span>
                  {s.count > 1 ? (
                    <span className="flex-none text-[10.5px] text-[var(--pg-dim)]">
                      ×{s.count}
                    </span>
                  ) : null}
                  {hasErrors ? (
                    <span className="flex-none rounded-[4px] bg-[var(--wb-red-wash)] px-1 text-[10px] text-[var(--wb-red)]">
                      {s.errors} err
                    </span>
                  ) : null}
                </span>
                <span className="h-1.5 overflow-hidden rounded-[2px] bg-[var(--pg-line)]">
                  <span
                    className="block h-full rounded-[2px] transition-[width] duration-300"
                    style={{
                      width: `${pct}%`,
                      minWidth: s.durationMs > 0 ? "3px" : undefined,
                      background: hasErrors
                        ? "var(--wb-red)"
                        : s.name === "a2ui.stream" || s.name === "a2ui.chat"
                          ? "var(--pg-dynamic)"
                          : "var(--pg-fixed)",
                    }}
                  />
                </span>
                <span
                  className={cn(
                    "text-right tabular-nums",
                    hasErrors
                      ? "text-[var(--wb-red)]"
                      : "text-muted-foreground",
                  )}
                >
                  {fmtSpanMs(s.durationMs)}
                </span>
              </li>
            );
          })}
        </ul>
      ) : (
        <p className="font-mono text-[11.5px] text-[var(--pg-dim)]">
          Collecting span timings…
        </p>
      )}

      {chatSpan && stageSpans.length > 0 ? (
        <div className="flex items-center justify-between gap-2 border-t border-[var(--pg-line)] pt-1.5 font-mono text-[11px] text-[var(--pg-dim)]">
          <span>
            {chatSpan.name}{" "}
            <span className="text-[var(--pg-faint)]">(end-to-end)</span>
          </span>
          <span
            className={cn(
              "tabular-nums",
              (chatSpan.errors ?? 0) > 0 && "text-[var(--wb-red)]",
            )}
          >
            {fmtSpanMs(chatSpan.durationMs)}
          </span>
        </div>
      ) : null}
    </div>
  );
}

/** transitions.dev matrix dot loader (4x4). */
function MatrixDots({ idle }: { idle?: boolean }) {
  return (
    <span
      className={cn("t-matrix flex-none", idle && "opacity-60")}
      aria-hidden
    >
      {Array.from({ length: 16 }, (_, i) => (
        <i
          key={i}
          style={
            { "--d": ((i % 4) + Math.floor(i / 4)) * 90 } as React.CSSProperties
          }
        />
      ))}
    </span>
  );
}

/** transitions.dev success check, played once when a run finishes. */
function SuccessCheck() {
  return (
    <span
      className="t-success-check text-[var(--pg-fixed)]"
      data-state="in"
      style={
        {
          "--check-y-amount": "6px",
          "--check-blur-from": "3px",
        } as React.CSSProperties
      }
      aria-hidden
    >
      <svg width="12" height="12" viewBox="0 0 12 12" fill="none">
        <path
          d="M2.5 6.2 5 8.5 9.5 3.5"
          stroke="currentColor"
          strokeWidth="1.6"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      </svg>
    </span>
  );
}
