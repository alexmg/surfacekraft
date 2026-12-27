"use client";

import {
  createContext,
  memo,
  useContext,
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
} from "react";
import type { RefObject } from "react";
import type { ActivityMessage } from "@ag-ui/client";
import { A2UI_ACTIVITY_TYPE } from "@/a2ui/protocol";
import { INTELLIGENT_UI_ACTIVITY_TYPE } from "@/components/intelligent-ui/schema";
import { MCP_APP_ACTIVITY_TYPE } from "@/components/mcp-apps/schema";
import { useAgent, useRenderActivityMessage } from "@/lib/agui-client";
import { ChevronDown, Code2, Scan } from "lucide-react";
import { DotOutline } from "@/a2ui/catalog/renderers/blueprint";
import { useMode } from "@/components/app/providers";
import type { Mode } from "@/components/app/providers";
import { useSend } from "@/components/app/use-send";
import { modelLabel } from "@/lib/model-options";
import { nodeElements, nodeRect } from "@/lib/node-rects";
import { latestComponents, useRunStore } from "@/lib/run-store";
import type { A2UIOp, RunRecord } from "@/lib/run-store";
import { cn } from "@/lib/utils";
import { focusRing } from "./composer";
import { activeId, runStatus, useLink } from "./lines";
import type { LineFormat } from "./lines";
import { runOf } from "./turns";
import type { Turn } from "./turns";
import {
  useViewportState,
  ViewportControls,
  ViewportFrame,
} from "./viewport-frame";

const reducedMotion = () =>
  typeof matchMedia === "function" &&
  matchMedia("(prefers-reduced-motion: reduce)").matches;

/** The surface the writes pane shows, and what the thread needs to link its lines to its components. */
export type Selection = {
  /** The surface's activity message id. */
  key: string | null;
  count: number;
  format: LineFormat;
  lineOf: Map<string, number>;
  ops: A2UIOp[] | null;
};

/** Selects a turn's surface (or a specific artifact inside a multi-artifact turn). `open`: on a phone, open the inspector too. */
export type OnSelect = (
  turnId: string,
  open: boolean,
  artifactKey?: string,
) => void;

/** Whether the selected surface's lines are on screen beside the conversation (panel not collapsed). */
export const LinesBeside = createContext(true);

/**
 * The conversation: each prompt with the UI it asked for, inline, painting as the model writes it. Surfaces render through the provider's A2UI activity renderer
 * (src/components/app/surface-renderer.tsx), so their buttons and inputs still reach the agent.
 */
export function Thread({
  turns,
  selection,
  onSelect,
}: {
  turns: Turn[];
  selection: Selection;
  onSelect: OnSelect;
}) {
  const scroller = useRef<HTMLDivElement>(null);
  const lastId = turns[turns.length - 1]?.id ?? null;

  // The last turn is at least as tall as the view, so a new prompt can scroll to the top and its UI paints below it, in view.
  useLayoutEffect(() => {
    const el = scroller.current;
    if (!el || typeof ResizeObserver === "undefined") return;
    const ro = new ResizeObserver(() =>
      el.style.setProperty("--thread-h", `${el.clientHeight}px`),
    );
    ro.observe(el);
    return () => ro.disconnect();
  }, []);

  // A click or key press inside a surface can start a turn of its own (A2UI forwards the action
  // to the agent). That turn does not take the view: the surface the visitor is using stays in sight.
  const actedAt = useRef(0);
  const quiet = useRef(new Set<string>()).current;
  const seen = useRef<string | null>(null);
  if (
    lastId &&
    seen.current !== null &&
    lastId !== seen.current &&
    performance.now() - actedAt.current < 4000
  )
    quiet.add(lastId);

  // A new prompt brings its turn to the top. A chat restored from earlier opens on its last turn.
  useLayoutEffect(() => {
    const el = scroller.current;
    if (!el || !lastId || lastId === seen.current) return;
    const restored = seen.current === null;
    seen.current = lastId;
    const turn = el.querySelector<HTMLElement>(
      `[data-turn="${CSS.escape(lastId)}"]`,
    );
    if (!turn) return;
    // A turn from a surface action: kept in view as its answer grows, until the visitor scrolls.
    if (quiet.has(lastId)) {
      let moved = false;
      const stop = () => {
        moved = true;
      };
      const ro = new ResizeObserver(() => {
        if (!moved) turn.scrollIntoView({ block: "nearest" });
      });
      ro.observe(turn);
      el.addEventListener("wheel", stop, { passive: true });
      el.addEventListener("touchmove", stop, { passive: true });
      return () => {
        ro.disconnect();
        el.removeEventListener("wheel", stop);
        el.removeEventListener("touchmove", stop);
      };
    }
    const toTurn = (smooth: boolean) => {
      const top =
        turn.getBoundingClientRect().top -
        el.getBoundingClientRect().top +
        el.scrollTop -
        32;
      el.scrollTo({
        top,
        behavior: smooth && !reducedMotion() ? "smooth" : "auto",
      });
    };
    toTurn(!restored);
    // What is above the new turn can still change height as it settles (an earlier surface re-renders when a
    // run starts; restored surfaces measure a moment after they mount). Until the visitor scrolls, the turn
    // stays where it was put, 32px under the top.
    let moved = false;
    const stop = () => {
      moved = true;
    };
    const keys = (e: KeyboardEvent) => {
      if (/^(Arrow(Up|Down)|Page(Up|Down)|Home|End| )$/.test(e.key)) stop();
    };
    let first = true;
    const ro = new ResizeObserver(() => {
      // The first callback is the observe itself: the smooth scroll above is already on its way.
      if (first) {
        first = false;
        return;
      }
      if (!moved) toTurn(false);
    });
    const content = el.firstElementChild;
    if (content) ro.observe(content);
    // Any wheel, touch, scroll key or press in the thread (dragging its scrollbar included), or a jump to a
    // component from the lines pane, hands the view back.
    el.addEventListener("wheel", stop, { passive: true });
    el.addEventListener("touchmove", stop, { passive: true });
    el.addEventListener("pointerdown", stop);
    el.addEventListener("keydown", keys);
    el.addEventListener("a2ui:visitor-scroll", stop);
    return () => {
      el.removeEventListener("a2ui:visitor-scroll", stop);
      ro.disconnect();
      el.removeEventListener("wheel", stop);
      el.removeEventListener("touchmove", stop);
      el.removeEventListener("pointerdown", stop);
      el.removeEventListener("keydown", keys);
    };
  }, [lastId]);

  // Where each surface shows. An update changes an earlier surface in place, and a typed follow-up brings
  // that surface down under itself, so the answer sits under its question. A click inside a surface (a
  // quiet turn) changes it where the visitor is looking.
  const runs = useRunStore((s) => s.runs);
  const updatedKeyOf = new Map<string, string>();
  const shownAt = new Map<string, string>();
  for (const t of turns) {
    if (t.artifacts.length > 0) {
      for (const a of t.artifacts) {
        shownAt.set(a.key, t.id);
      }
      continue;
    }
    // The update may reach the surface without touching its activity message: its tool result names the surface.
    const key = runOf(t, runs)?.surfaceKey ?? t.updatedKey;
    if (!key) continue;
    updatedKeyOf.set(t.id, key);
    if (!quiet.has(t.id)) shownAt.set(key, t.id);
  }

  return (
    <div
      ref={scroller}
      className="wb-scroll relative min-h-0 flex-1 overflow-y-auto overflow-x-hidden [overflow-anchor:none]"
      data-thread
      onPointerDownCapture={(e) => {
        if ((e.target as Element).closest?.(".wb-floor"))
          actedAt.current = performance.now();
      }}
      onKeyDownCapture={(e) => {
        if (
          (e.key === "Enter" || e.key === " ") &&
          (e.target as Element).closest?.(".wb-floor")
        )
          actedAt.current = performance.now();
      }}
    >
      <div className="mx-auto w-full max-w-[1440px] px-8 max-[1279px]:px-6">
        <HoverArea selection={selection}>
          <ol
            aria-label="Conversation"
            className="flex flex-col gap-10 pb-6 pt-8"
            data-wb-turns
          >
            {turns.map((t, i) => {
              const updatedKey = updatedKeyOf.get(t.id) ?? null;
              const mineKeys =
                t.artifacts.length > 0
                  ? t.artifacts.map((a) => a.key)
                  : updatedKey
                    ? [updatedKey]
                    : [];
              const showKeys = mineKeys.filter(
                (key) => shownAt.get(key) === t.id,
              );
              return (
                <TurnView
                  key={t.id}
                  turn={t}
                  showKeys={showKeys}
                  updatedKey={updatedKey}
                  last={i === turns.length - 1}
                  fill={i === turns.length - 1 && !quiet.has(t.id)}
                  selection={selection}
                  onSelect={onSelect}
                  scroller={scroller}
                />
              );
            })}
          </ol>
        </HoverArea>
      </div>
    </div>
  );
}

/* ───────────────────────── component -> line ───────────────────────── */

/**
 * Hovering a component of the selected surface lights its line. One listener for the whole thread; its
 * children are passed in, so a hover re-renders this wrapper and not the conversation.
 */
function HoverArea({
  selection,
  children,
}: {
  selection: Selection;
  children: React.ReactNode;
}) {
  const { highlight, setHover } = useLink();
  return (
    <div
      onPointerOver={(e) => {
        if (!highlight) return;
        const target = e.target as Element;
        const floor = target.closest?.("[data-link-floor]");
        setHover(
          floor
            ? surfaceHover(target, floor, selection.ops, selection.lineOf)
            : null,
        );
      }}
      onPointerLeave={() => {
        if (highlight) setHover(null);
      }}
    >
      {children}
    </div>
  );
}

/** The innermost component under the pointer that has a line of its own. */
function surfaceHover(
  target: Element,
  host: Element,
  ops: A2UIOp[] | null,
  lineOf: Map<string, number>,
) {
  if (!ops) return null;
  const idOf = new Map<Element, string>();
  for (const [id, el] of nodeElements(host, ops)) idOf.set(el, id);
  for (
    let el: Element | null = target;
    el && el !== host;
    el = el.parentElement
  ) {
    const id = idOf.get(el);
    if (id && lineOf.has(id)) return { id, from: "surface" as const };
  }
  return null;
}

/* ───────────────────────── one turn ───────────────────────── */

const TurnView = memo(function TurnView({
  turn,
  showKeys,
  updatedKey,
  last,
  fill,
  selection,
  onSelect,
  scroller,
}: {
  turn: Turn;
  /** The artifacts drawn under this turn (ordered, multi-artifact safe) when no later turn took them down. */
  showKeys: string[];
  /** The earlier surface this turn changed, if any. */
  updatedKey: string | null;
  last: boolean;
  /** At least as tall as the view, so the turn can scroll to the top with room for its UI below. */
  fill: boolean;
  selection: Selection;
  onSelect: OnSelect;
  scroller: RefObject<HTMLDivElement | null>;
}) {
  const run = useRunStore((s) => runOf(turn, s.runs));
  const running = run?.status === "running";
  // This turn's surface was taken further down by a later follow-up; or this turn changed one that stays above.
  const movedDown = turn.artifacts.length > 0 && showKeys.length === 0;
  const updated = showKeys.length === 0 && turn.artifacts.length === 0 ? updatedKey : null;

  const reasoningText = (turn.reasoning || run?.reasoning?.text || "").trim();
  const reasoningActive = Boolean(running && run?.reasoning?.active);
  const reasoningMs =
    run?.reasoning?.tStart != null && run?.reasoning?.tEnd != null
      ? Math.max(0, run.reasoning.tEnd - run.reasoning.tStart)
      : null;

  return (
    <li
      data-turn={turn.id}
      className={cn(
        "flex flex-col gap-3",
        fill && "min-h-[calc(var(--thread-h,0px)-40px)]",
      )}
    >
      <Bubble text={turn.prompt} />
      {reasoningText ? (
        <ReasoningBlock
          text={reasoningText}
          active={reasoningActive}
          durationMs={reasoningMs}
        />
      ) : null}
      {showKeys.length > 0 ? (
        <div className="flex flex-col gap-4" data-turn-artifacts={showKeys.length}>
          {showKeys.map((key) => (
            <SurfaceBlock
              key={key}
              surfaceKey={key}
              turnId={turn.id}
              run={run}
              sel={key === selection.key ? selection : null}
              onSelect={onSelect}
              scroller={scroller}
            />
          ))}
        </div>
      ) : movedDown ? (
        <p className="text-[13.5px] text-[var(--pg-dim)]" data-moved>
          Updated below.
        </p>
      ) : updated ? (
        <p
          className="flex flex-wrap items-center gap-x-2.5 gap-y-1 text-[13.5px] text-[var(--pg-dim)]"
          data-updated={updated}
        >
          {running ? (
            <span
              aria-hidden
              className="wb-pulse size-1.5 flex-none rounded-full bg-[var(--wb-blue)]"
            />
          ) : null}
          {running ? "Changing the UI above." : "Changed the UI above."}
          <button
            type="button"
            onClick={() => {
              onSelect(turn.id, false, updated);
              scroller.current
                ?.querySelector(`[data-surface-block="${CSS.escape(updated)}"]`)
                ?.scrollIntoView({
                  block: "start",
                  behavior: reducedMotion() ? "auto" : "smooth",
                });
            }}
            className={cn(
              "rounded-sm font-medium text-foreground underline decoration-[var(--pg-line-strong)] underline-offset-4 hover:decoration-foreground",
              focusRing,
            )}
          >
            Show it
          </button>
        </p>
      ) : running ? (
        // Before the run has a surface: the same block, so its frame stays put when the surface arrives.
        <SurfaceBlock
          surfaceKey={null}
          turnId={turn.id}
          run={run}
          sel={null}
          onSelect={onSelect}
          scroller={scroller}
        />
      ) : null}
      {turn.text ? (
        <p className="max-w-[62ch] whitespace-pre-wrap text-[14.5px] leading-relaxed text-foreground/90">
          {turn.text}
        </p>
      ) : null}
      {run ? <RunNotice run={run} latest={last} /> : null}
    </li>
  );
});

function Bubble({ text }: { text: string }) {
  return (
    <div className="flex justify-end">
      <p
        className="max-w-[min(80%,560px)] whitespace-pre-wrap break-words rounded-[10px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-4 py-2.5 text-[14.5px] leading-[1.5] text-foreground"
        data-wb-bubble
      >
        {text}
      </p>
    </div>
  );
}

function ReasoningBlock({
  text,
  active,
  durationMs,
}: {
  text: string;
  active: boolean;
  durationMs: number | null;
}) {
  const [open, setOpen] = useState(active);
  const [manual, setManual] = useState(false);

  useEffect(() => {
    if (!manual) {
      setOpen(active);
    }
  }, [active, manual]);

  const label = active
    ? "Thinking…"
    : durationMs != null
      ? `Thought for ${durationMs < 1000 ? `${durationMs} ms` : `${(durationMs / 1000).toFixed(1)} s`}`
      : "Reasoning";

  return (
    <div
      data-reasoning-block
      className="max-w-[844px] rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)]/70"
    >
      <button
        type="button"
        aria-expanded={open}
        onClick={() => {
          setManual(true);
          setOpen((v) => !v);
        }}
        className={cn(
          "flex w-full items-center justify-between gap-2 px-3 py-2 text-left font-mono text-[12px] text-[var(--pg-dim)] transition-colors hover:text-foreground",
          focusRing,
        )}
      >
        <span className="flex items-center gap-2">
          {active ? (
            <span
              aria-hidden
              className="wb-pulse size-1.5 flex-none rounded-full bg-[var(--wb-blue)]"
            />
          ) : null}
          <span>{label}</span>
        </span>
        <ChevronDown
          className={cn(
            "size-3.5 transition-transform duration-200 motion-reduce:transition-none",
            open && "rotate-180",
          )}
          aria-hidden
        />
      </button>
      <div
        className="wb-disclosure"
        data-open={open || undefined}
        inert={!open || undefined}
        aria-hidden={!open || undefined}
      >
        <div>
          <div className="border-t border-[var(--pg-line)] px-3 py-2.5">
            <p className="wb-scroll max-h-64 overflow-y-auto whitespace-pre-wrap break-words font-mono text-[12px] leading-relaxed text-muted-foreground">
              {text}
            </p>
          </div>
        </div>
      </div>
    </div>
  );
}

/**
 * A surface of the conversation, on its architectural-grid floor, with the chip that shows its lines. With no
 * `surfaceKey` (a run that has not drawn yet) it is the floor with one generation frame and the run's status.
 */
function SurfaceBlock({
  surfaceKey,
  turnId,
  run,
  sel,
  onSelect,
  scroller,
}: {
  surfaceKey: string | null;
  turnId: string;
  run: RunRecord | undefined;
  sel: Selection | null;
  onSelect: OnSelect;
  scroller: RefObject<HTMLDivElement | null>;
}) {
  const { models } = useMode();
  const { highlight } = useLink();
  const viewport = useViewportState(null);
  const message = useSurfaceMessage(surfaceKey);
  const floor = useRef<HTMLDivElement>(null);
  const written = run?.lines.filter((l) => l.kind === "line") ?? [];
  const format: LineFormat = sel
    ? sel.format
    : (written[written.length - 1]?.format ??
      (run?.format === "json" ? "json" : "express"));
  const count = sel ? sel.count : written.length;
  const running = run?.status === "running";
  const isIntelligentUi =
    message?.message.activityType === INTELLIGENT_UI_ACTIVITY_TYPE;
  const isMcpApp = message?.message.activityType === MCP_APP_ACTIVITY_TYPE;
  const mcpAppToolName = isMcpApp
    ? ((message?.message.content as { toolName?: string } | undefined)?.toolName ?? "app")
    : "";
  const intelligentUiGenerating =
    isIntelligentUi &&
    (message?.message.content as { generating?: boolean } | undefined)
      ?.generating !== false;
  // Nothing to show yet: no surface, or a composed A2UI one, which exists from the moment the model starts and is
  // empty until its first statement compiles.
  const waiting =
    !message ||
    (!isIntelligentUi &&
      !isMcpApp &&
      running &&
      !latestComponents(
        ((message.message.content as { operations?: A2UIOp[] }).operations ??
          []) as A2UIOp[],
      ).length);
  return (
    <div data-surface-block={surfaceKey ?? undefined} className="scroll-mt-4">
      <SurfaceMeta
        chip={!!surfaceKey}
        selected={!!sel}
        showHighlight={!isIntelligentUi && !isMcpApp}
        label={
          isIntelligentUi
            ? `Intelligent UI · ${intelligentUiGenerating ? "streaming" : "sandbox"}`
            : isMcpApp
              ? `MCP App · ${mcpAppToolName}`
              : `${format === "json" ? "JSON" : "Express"}${count ? ` · ${count} ${count === 1 ? "line" : "lines"}` : ""}`
        }
        onOpen={() => onSelect(turnId, true, surfaceKey ?? undefined)}
        status={run?.status}
        meta={
          run
            ? [
                run.rail === "auto" && run.resolvedProtocol
                  ? `Auto → ${run.resolvedProtocol}`
                  : null,
                run.model ? modelLabel(run.model, models) : null,
                run.path === "fixed" ? "template" : null,
                running ? runStatus(run) : STATUS[run.status],
              ]
                .filter(Boolean)
                .join(" · ")
            : null
        }
      >
        {message && !waiting ? (
          <ViewportControls
            width={viewport.width}
            availWidth={viewport.availWidth}
            onChange={viewport.setWidth}
            compact
          />
        ) : null}
      </SurfaceMeta>
      <div
        ref={floor}
        className={cn(
          "wb-floor relative rounded-[10px] border p-5 transition-colors",
          sel ? "border-[var(--pg-line-strong)]" : "border-[var(--pg-line)]",
        )}
        data-link-floor={sel && highlight ? "" : undefined}
        // Any click on a surface selects it (a button inside it still does its own thing).
        onPointerDownCapture={() => {
          if (!sel) onSelect(turnId, false, surfaceKey ?? undefined);
        }}
      >
        {message ? (
          <ViewportFrame
            width={viewport.width}
            onWidthChange={viewport.setWidth}
            onAvailWidthChange={viewport.setAvailWidth}
          >
            <LiveSurface message={message.message} version={message.version} />
          </ViewportFrame>
        ) : null}
        {waiting ? <Waiting /> : null}
        {sel && highlight ? (
          <LinkOverlay
            content={floor}
            scroller={scroller}
            ops={sel.ops}
            lineOf={sel.lineOf}
          />
        ) : null}
      </div>
    </div>
  );
}

/** A finished run's word for the meta line; a running one shows its latest step instead (`runStatus`). */
const STATUS: Record<RunRecord["status"], string | null> = {
  running: null,
  done: null,
  error: "failed",
  stopped: "stopped",
};

function SurfaceMeta({
  chip = true,
  selected,
  showHighlight = true,
  label,
  onOpen,
  status,
  meta,
  children,
}: {
  /** false: no surface yet, so no lines to show; the row keeps its height for the chip that comes. */
  chip?: boolean;
  selected: boolean;
  showHighlight?: boolean;
  label: string;
  onOpen: () => void;
  status?: RunRecord["status"];
  meta: React.ReactNode;
  children?: React.ReactNode;
}) {
  const beside = useContext(LinesBeside);
  const { highlight, toggleHighlight } = useLink();
  return (
    <div className="@container mb-2 flex min-h-7 min-w-0 items-center gap-2 sm:gap-3">
      {chip ? (
        <button
          type="button"
          data-code-chip
          aria-pressed={selected}
          title={
            selected && beside
              ? "These lines show beside the conversation"
              : "Show the lines that made this UI"
          }
          onClick={onOpen}
          className={cn(
            "inline-flex h-7 flex-none items-center gap-1.5 rounded-[6px] border px-2.5 font-mono text-[12px] transition-colors",
            selected
              ? "border-[var(--pg-line-strong)] bg-[var(--pg-raised)] text-foreground"
              : "border-[var(--pg-line)] text-[var(--pg-dim)] hover:border-[var(--pg-line-strong)] hover:text-foreground",
            focusRing,
          )}
        >
          <Code2 className="size-3.5" aria-hidden />
          {label}
        </button>
      ) : null}
      {meta ? (
        <span
          className={cn(
            "flex min-w-0 items-center gap-2 font-mono text-[12px]",
            status === "error"
              ? "text-[var(--wb-red)]"
              : "text-[var(--pg-dim)]",
          )}
        >
          {status === "running" ? (
            <span
              aria-hidden
              className="wb-pulse size-1.5 flex-none rounded-full bg-[var(--wb-blue)]"
            />
          ) : null}
          {/* The run's latest step while it runs ("Writing A2UI Express"), said quietly, also to a screen reader. */}
          <span className="truncate" aria-live="polite">
            {meta}
          </span>
        </span>
      ) : null}
      <div className="ml-auto flex flex-none items-center gap-1.5">
        {children}
        {chip && selected && showHighlight ? (
          <button
            type="button"
            data-toggle-highlight
            aria-pressed={highlight}
            aria-label={
              highlight
                ? "Turn off component highlighting"
                : "Turn on component highlighting"
            }
            title={
              highlight
                ? "Component highlighting on hover/pin is active — click to turn off"
                : "Component highlighting is off — click to turn on"
            }
            onClick={toggleHighlight}
            className={cn(
              "inline-flex h-7 flex-none items-center gap-1.5 rounded-[6px] border px-2 font-mono text-[11.5px] transition-colors",
              highlight
                ? "border-[var(--wb-blue-line)] bg-[var(--wb-blue-wash)] text-[var(--wb-blue)] hover:bg-[var(--wb-blue-wash)]/80"
                : "border-[var(--pg-line)] text-[var(--pg-dim)] hover:border-[var(--pg-line-strong)] hover:text-foreground",
              focusRing,
            )}
          >
            <Scan className="size-3.5" aria-hidden />
            <span className="hidden @[400px]:inline">Highlight</span>
          </button>
        ) : null}
      </div>
    </div>
  );
}

/* ───────────────────────── line -> component ───────────────────────── */

type Box = { x: number; y: number; w: number; h: number };

/**
 * The blue outline around the component of the line under the pointer or focus (or pinned), tagged with
 * its line number. Measured every frame while it shows: the surface keeps moving as it paints. A line
 * hovered in the writes pane scrolls the conversation to its component.
 */
function LinkOverlay({
  content,
  scroller,
  ops,
  lineOf,
}: {
  content: RefObject<HTMLDivElement | null>;
  scroller: RefObject<HTMLDivElement | null>;
  ops: A2UIOp[] | null;
  lineOf: Map<string, number>;
}) {
  const link = useLink();
  const id = activeId(link);
  const fromLine = link.hover ? link.hover.from === "line" : !!link.pinned;
  const [box, setBox] = useState<Box | null>(null);
  useEffect(() => {
    if (!id || !ops) {
      setBox(null);
      return;
    }
    let raf = 0;
    let el: HTMLElement | undefined;
    let last = "";
    let scrolled = !fromLine;
    const tick = () => {
      const host = content.current;
      if (host && (!el || !el.isConnected))
        el = nodeElements(host, ops).get(id);
      const r = el ? nodeRect(el) : null;
      if (host && r) {
        const c = host.getBoundingClientRect();
        const next = {
          x: Math.round(r.left - c.left),
          y: Math.round(r.top - c.top),
          w: Math.round(r.width),
          h: Math.round(r.height),
        };
        const sig = `${next.x},${next.y},${next.w},${next.h}`;
        if (sig !== last) {
          last = sig;
          setBox(next);
        }
        const sc = scroller.current;
        if (!scrolled && sc) {
          scrolled = true;
          const s = sc.getBoundingClientRect();
          const above = r.top < s.top + 24;
          const below = r.bottom > s.bottom - 24;
          if (above || below) {
            const delta =
              above || r.height > s.height - 64
                ? r.top - s.top - 40
                : r.bottom - s.bottom + 40;
            // The visitor asked for this component: the pin on the newest turn lets go.
            sc.dispatchEvent(new Event("a2ui:visitor-scroll"));
            sc.scrollBy({
              top: delta,
              behavior: reducedMotion() ? "auto" : "smooth",
            });
          }
        }
      } else if (last !== "none") {
        last = "none";
        setBox(null);
      }
      raf = requestAnimationFrame(tick);
    };
    tick();
    return () => cancelAnimationFrame(raf);
  }, [id, ops, fromLine, content, scroller]);
  if (!box || !id) return null;
  const n = lineOf.get(id);
  return (
    <div
      aria-hidden
      className="wb-link-box"
      style={{
        left: box.x - 4,
        top: box.y - 4,
        width: box.w + 8,
        height: box.h + 8,
      }}
      data-link-box={id}
    >
      {n ? <span className="wb-link-tag">line {n}</span> : null}
    </div>
  );
}

/* ───────────────────────── surfaces ───────────────────────── */

/** What changes a surface or Intelligent UI widget activity message. */
function surfaceVersion(message: ActivityMessage) {
  if (message.activityType === MCP_APP_ACTIVITY_TYPE) {
    const c = message.content as {
      appId?: string;
      status?: string;
      isError?: boolean;
      toolResult?: unknown;
      html?: string;
    };
    return `mcp|${c.appId ?? ""}|${c.status ?? ""}|${c.isError ?? false}|${c.html?.length ?? 0}|${hash(JSON.stringify(c.toolResult ?? null))}`;
  }
  if (message.activityType === INTELLIGENT_UI_ACTIVITY_TYPE) {
    const c = message.content as {
      initialHeight?: number;
      generating?: boolean;
      cssComplete?: boolean;
      html?: string[];
      htmlComplete?: boolean;
      jsFunctionsComplete?: boolean;
      jsExpressions?: string[];
      jsExpressionsComplete?: boolean;
      placeholderMessages?: string[];
    };
    return `iui|${c.initialHeight ?? ""}|${c.generating}|${c.cssComplete}|${c.html?.length ?? 0}|${c.htmlComplete}|${c.jsFunctionsComplete}|${c.jsExpressions?.length ?? 0}|${c.jsExpressionsComplete}|${c.placeholderMessages?.length ?? 0}`;
  }
  const c = message.content as {
    operations?: unknown[];
    status?: string;
    rejected?: unknown[];
  };
  // The operations' content, not only their count: a template fills its placeholders by patching the operations
  // already there, which leaves the count as it was.
  return `${c.operations?.length ?? 0}|${hash(JSON.stringify(c.operations ?? []))}|${c.status}|${c.rejected?.length ?? 0}`;
}

/** A short, cheap fingerprint of a string (FNV-1a), to tell one version of a surface from the next. */
function hash(text: string) {
  let h = 0x811c9dc5;
  for (let i = 0; i < text.length; i++) {
    h ^= text.charCodeAt(i);
    h = Math.imul(h, 0x01000193);
  }
  return (h >>> 0).toString(36);
}

/**
 * Agent events, once a frame. The workbench subscribes when it mounts, before any run: a subscriber added
 * during a run hears nothing of that run, and the thread (after the landing) and its surface blocks mount
 * mid-run. Activity deltas do not report a messages change, so blocks re-read their surface after any event
 * and when a run ends.
 */
const pulse = new Set<() => void>();

export function useAgentPulse() {
  const { agent } = useAgent({ agentId: "default", updates: [] });
  useEffect(() => {
    if (!agent) return;
    let raf = 0;
    const later = () => {
      if (!raf)
        raf = requestAnimationFrame(() => {
          raf = 0;
          pulse.forEach((fn) => fn());
        });
    };
    const sub = agent.subscribe({
      onMessagesChanged: later,
      onEvent: later,
      onRunFinalized: later,
    });
    return () => {
      cancelAnimationFrame(raf);
      sub.unsubscribe();
    };
  }, [agent]);
}

/** The activity message of a surface, re-rendered only when the surface changed. */
function useSurfaceMessage(
  key: string | null,
): { message: ActivityMessage; version: string } | null {
  const { agent } = useAgent({ agentId: "default", updates: [] });
  const [state, setState] = useState<{
    message: ActivityMessage;
    version: string;
  } | null>(null);
  useEffect(() => {
    if (!agent) return;
    let last = "";
    const read = () => {
      const m = key
        ? (agent.messages.find(
            (x) =>
              x.id === key &&
              x.role === "activity" &&
              (x.activityType === A2UI_ACTIVITY_TYPE ||
                x.activityType === INTELLIGENT_UI_ACTIVITY_TYPE ||
                x.activityType === MCP_APP_ACTIVITY_TYPE),
          ) as ActivityMessage | undefined)
        : undefined;
      const version = m ? surfaceVersion(m) : "";
      if (version === last) return;
      last = version;
      setState(m ? { message: m, version } : null);
    };
    read();
    pulse.add(read);
    return () => {
      pulse.delete(read);
    };
  }, [agent, key]);
  return state;
}

/**
 * The surface of an activity message, through the provider's activity renderers (the playground's mirror,
 * then A2UI's own). Re-rendered only when the surface changed, not when a hover lights a line.
 */
const LiveSurface = memo(
  function LiveSurface({
    message,
  }: {
    message: ActivityMessage;
    version: string;
  }) {
    const { renderActivityMessage } = useRenderActivityMessage();
    return <div className="wb-surface">{renderActivityMessage(message)}</div>;
  },
  (a, b) => a.message.id === b.message.id && a.version === b.version,
);

/** Nothing has drawn yet: one transitions.dev generation frame, the shape of a pending component's (Blueprint). */
function Waiting() {
  return (
    <div
      aria-hidden
      className="wb-wait gen-field min-h-[132px] rounded-[8px]"
      data-waiting
    >
      <DotOutline r={11} />
    </div>
  );
}

/** A failed or stopped run, in plain words. The latest one can be asked again (same prompt and mode, the model picked now). */
function RunNotice({ run, latest }: { run: RunRecord; latest: boolean }) {
  const { send, running } = useSend();
  if (run.status !== "error" && run.status !== "stopped") return null;
  const stopped = run.status === "stopped";
  return (
    <div
      role={stopped ? "status" : "alert"}
      data-run-notice={run.status}
      className={cn(
        "flex flex-wrap items-center gap-x-3 gap-y-2 rounded-[10px] px-4 py-3 text-[14px]",
        stopped
          ? "border border-[var(--pg-line)] bg-[var(--pg-panel)] text-[var(--pg-dim)]"
          : "border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] text-foreground",
      )}
    >
      <span className="min-w-0 flex-1">{stopped ? "Stopped." : run.error}</span>
      {latest && !running ? (
        <button
          type="button"
          onClick={() => void send(run.prompt, { mode: run.mode as Mode })}
          className={cn(
            "flex-none rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-2.5 py-1 text-[13px] font-medium text-foreground transition-colors hover:bg-[var(--pg-raised)]",
            focusRing,
          )}
        >
          {stopped ? "Ask again" : "Retry"}
        </button>
      ) : null}
    </div>
  );
}
