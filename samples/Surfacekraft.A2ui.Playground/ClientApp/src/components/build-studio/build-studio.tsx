"use client";

import "./build-page.css";
import "./build-motion.css";
import {
  useCallback,
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import { Check, ChevronDown, Pause, Play, SkipBack, SkipForward } from "lucide-react";
import { DropdownMenu } from "radix-ui";
import { StaticSurface } from "@/components/app/static-surface";
import { useUIGeneration } from "@/components/app/use-ui-generation";
import { DesignSystemLogo } from "@/components/site/design-system-logo";
import { useDesignSystem } from "@/design-systems/context";
import { DESIGN_SYSTEMS, designSystemLabel } from "@/design-systems/registry";
import type { DesignSystemId } from "@/design-systems/registry";
import { present } from "@/lib/build-timeline";
import { nodeElements } from "@/lib/node-rects";
import {
  useViewportState,
  ViewportControls,
  ViewportFrame,
} from "@/components/playground/viewport-frame";
import { cn, focusRing } from "@/lib/utils";
import { fillRecipe } from "./recipes";
import type { Recipe, RecordedRun } from "./types";

const SPEEDS = [0.25, 0.5, 1] as const;
const LEAD_IN = 1200; // start this long before the first frame: the tail of the real wait
const HOLD = 3200; // pause on the finished surface before looping

type Rect = { x: number; y: number; w: number; h: number };

function readParams() {
  if (typeof window === "undefined") return new URLSearchParams();
  return new URLSearchParams(window.location.search);
}

export function WatchDesignSystemPicker() {
  const designSystem = useDesignSystem();
  return (
    <DropdownMenu.Root>
      <DropdownMenu.Trigger
        aria-label={`Design system: ${designSystemLabel(designSystem.id)}`}
        title="Switch preview design system live during playback"
        data-watch-design-system
        className={cn(
          "inline-flex h-8 flex-none items-center gap-1.5 rounded-[6px] border border-border bg-secondary/50 px-2.5 text-[12.5px] font-medium text-foreground transition-colors hover:bg-secondary",
          focusRing,
        )}
      >
        <DesignSystemLogo id={designSystem.id} className="size-3.5" />
        <span>{designSystemLabel(designSystem.id)}</span>
        <ChevronDown className="size-3.5 opacity-60" aria-hidden />
      </DropdownMenu.Trigger>
      <DropdownMenu.Portal>
        <DropdownMenu.Content
          side="bottom"
          align="end"
          sideOffset={6}
          className="z-50 w-[18.5rem] rounded-[10px] border border-border bg-popover p-1.5 text-popover-foreground shadow-lg"
        >
          <DropdownMenu.Label className="px-2 pb-0.5 pt-1 text-[12px] font-medium text-muted-foreground">
            Design system
          </DropdownMenu.Label>
          <p className="px-2 pb-1.5 text-[11.5px] leading-snug text-muted-foreground/80">
            Re-skins the recorded A2UI surface live with zero backend changes.
          </p>
          <DropdownMenu.RadioGroup
            value={designSystem.id}
            onValueChange={(v) => designSystem.setId(v as DesignSystemId)}
          >
            {DESIGN_SYSTEMS.map((d) => (
              <DropdownMenu.RadioItem
                key={d.id}
                value={d.id}
                data-design-system={d.id}
                className="relative flex cursor-pointer select-none items-start gap-2.5 rounded-[6px] px-2.5 py-2 text-left text-[13px] outline-none data-[highlighted]:bg-secondary data-[state=checked]:bg-secondary/70"
              >
                <DesignSystemLogo
                  id={d.id}
                  className="mt-[2px] size-4 flex-none"
                />
                <span className="min-w-0 flex-1">
                  <span className="flex items-baseline gap-1.5 leading-tight">
                    <span className="font-medium text-foreground">
                      {d.label}
                    </span>
                    <span className="text-[11.5px] text-muted-foreground">
                      {d.note}
                    </span>
                  </span>
                  <span className="mt-0.5 block text-[12px] leading-snug text-muted-foreground">
                    {d.hint}
                  </span>
                </span>
                <span className="mt-0.5 flex size-4 flex-none items-center justify-center">
                  <DropdownMenu.ItemIndicator>
                    <Check
                      className="size-3.5 text-[#0369a1] dark:text-[#38bdf8]"
                      aria-hidden
                    />
                  </DropdownMenu.ItemIndicator>
                </span>
              </DropdownMenu.RadioItem>
            ))}
          </DropdownMenu.RadioGroup>
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  );
}

export function BuildStudio({
  runs,
  recipes,
}: {
  runs: RecordedRun[];
  recipes: Recipe[];
}) {
  const [runIdx, setRunIdx] = useState(0);
  const run = runs[runIdx];
  const start = Math.max(0, (run?.frames[0]?.t ?? 0) - LEAD_IN);
  const [T, setT] = useState(start);
  const [playing, setPlaying] = useState(true);
  const [speed, setSpeed] = useState<number>(1);
  const [cycle, setCycle] = useState(0);
  const viewport = useViewportState(null);
  const viewportWidth = viewport.width;

  // Deep links for screenshots: ?run=replay&t=5200&speed=0.5&paused=1
  useEffect(() => {
    const q = readParams();
    const r = runs.findIndex((x) => x.file === q.get("run"));
    if (r >= 0) setRunIdx(r);
    const t = Number(q.get("t"));
    if (q.has("t") && Number.isFinite(t)) setT(t);
    const s = Number(q.get("speed"));
    if (SPEEDS.includes(s as (typeof SPEEDS)[number])) setSpeed(s);
    if (q.get("paused") === "1") setPlaying(false);
  }, [runs]);

  const host = useRef<HTMLDivElement>(null);
  const snaps = run?.frames ?? [];
  const p = useMemo(() => present(snaps, T), [snaps, T]);
  const endAt = p.endAt;

  // The motion CSS the runtime types out beside the surface: the real recipes this run's parts play.
  const code = useMemo(() => {
    const final = present(snaps, Infinity).parts;
    const keys = new Set([
      "skeleton reveal",
      ...final
        .filter((x) => x.leaf || x.type === "Card" || x.type === "Section")
        .map((x) => fillRecipe(x.type)),
    ]);
    const lines = recipes
      .filter((r) => keys.has(r.key))
      .flatMap((r) => [...r.text.split("\n"), ""]);
    return lines.slice(0, 60);
  }, [snaps, recipes]);
  const finalCount = useMemo(
    () => present(snaps, Infinity).parts.length,
    [snaps],
  );
  const finalOps = useMemo(() => present(snaps, Infinity).ops, [snaps]);

  // transitions.dev UI generation (skeleton-texts), played per replay when the clock reaches the first frame.
  // The runtime has no progress control, so pause and step cancel it and show the surface as recorded;
  // it plays again on the next replay (loop, run pick or restart), not on resume mid-run.
  const replayKey = `${run?.file}-${cycle}`;
  const [genKey, setGenKey] = useState<string | null>(null);
  const [builtKey, setBuiltKey] = useState<string | null>(null);
  const wasGenerating = useRef(false);
  const nearFirst = p.firstAt != null && T >= p.firstAt && T - p.firstAt < 600;
  useEffect(() => {
    if (playing && nearFirst) setGenKey(replayKey);
  }, [playing, nearFirst, replayKey]);
  useEffect(() => {
    if (!playing) setGenKey(null);
  }, [playing]);
  // Re-measure the blueprint overlay at the new viewport width without dropping back to an empty frame.
  useEffect(() => {
    wasGenerating.current = false;
  }, [viewportWidth]);
  const generating = useUIGeneration(host, {
    runKey:
      playing && p.ops && genKey === replayKey && builtKey !== replayKey
        ? `${genKey}@${viewportWidth ?? "full"}`
        : null,
    mode: "skeleton-texts",
    duration: Math.min(3600, Math.max(1600, 2400 / speed)),
    steps: [
      "Reading the prompt",
      "Picking components",
      "Streaming A2UI",
      "Adding motion",
    ],
    done: `${finalCount} components ready`,
    title: run?.prompt,
    code,
    maxParts: 40,
  });

  // The runtime only draws its side panels (the parts log and the motion CSS) when the space beside the surface is on
  // screen, so while a build plays the surface is capped to the visible canvas; the rest shows once the build is done.
  useEffect(() => {
    if (generating) wasGenerating.current = true;
    else if (wasGenerating.current) {
      wasGenerating.current = false;
      setBuiltKey(replayKey);
    }
  }, [generating, replayKey]);
  const capped = playing && genKey === replayKey && builtKey !== replayKey;

  // Replay clock.
  const tRef = useRef(T);
  tRef.current = T;
  useEffect(() => {
    if (!playing) return;
    let raf = 0;
    let last = performance.now();
    const tick = (now: number) => {
      const next = tRef.current + (now - last) * speed;
      last = now;
      if (endAt && next > endAt + HOLD) {
        setT(start);
        setCycle((c) => c + 1);
      } else setT(next);
      raf = requestAnimationFrame(tick);
    };
    raf = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf);
  }, [playing, speed, endAt, start]);

  const pickRun = (i: number) => {
    setRunIdx(i);
    setT(Math.max(0, (runs[i]?.frames[0]?.t ?? 0) - LEAD_IN));
    setCycle((c) => c + 1);
    setPlaying(true);
  };

  const step = useCallback(
    (dir: 1 | -1) => {
      setPlaying(false);
      const ts = Array.from(new Set(p.events.map((e) => Math.round(e.t)))).sort(
        (a, b) => a - b,
      );
      const now = tRef.current;
      if (dir === 1) {
        const n = ts.find((t) => t > now + 0.5);
        setT(n ?? Math.max(now, endAt));
      } else {
        const prev = ts.filter((t) => t < now - 0.5).pop();
        if (prev == null || prev < start) return setT(start);
        if (prev < now - 0.5 && now > endAt) return setT(prev);
        setT(prev);
      }
    },
    [p.events, endAt, start],
  );

  // Keyboard: space play/pause, arrows step (never hijack focused buttons, radios, menus, or inputs).
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.defaultPrevented) return;
      const target = e.target as HTMLElement | null;
      if (
        target?.closest(
          'input,textarea,select,button,a,[role="button"],[role="radio"],[role="menuitem"],[role="tab"],[role="separator"],[contenteditable]',
        )
      ) {
        return;
      }
      if (e.key === " ") {
        e.preventDefault();
        setPlaying((v) => !v);
      } else if (e.key === "ArrowRight") step(1);
      else if (e.key === "ArrowLeft") step(-1);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [step]);

  // Measured rects of every component, relative to the stage.
  const [rects, setRects] = useState<Record<string, Rect>>({});
  const shownOps =
    playing && genKey === replayKey && finalOps ? finalOps : p.ops;
  const shownRef = useRef(shownOps);
  shownRef.current = shownOps;
  const measure = useCallback(() => {
    const el = host.current;
    if (!el || !shownRef.current) return;
    const root = el.getBoundingClientRect();
    const next: Record<string, Rect> = {};
    for (const [id, n] of nodeElements(el, shownRef.current)) {
      const b = (
        n.firstElementChild as HTMLElement | null
      )?.getBoundingClientRect();
      if (b)
        next[id] = {
          x: b.left - root.left,
          y: b.top - root.top,
          w: b.width,
          h: b.height,
        };
    }
    const sig = JSON.stringify(next);
    setRects((prev) => (JSON.stringify(prev) === sig ? prev : next));
  }, []);
  useLayoutEffect(measure);
  // The renderer mounts asynchronously: re-measure on any DOM or size change inside the stage.
  const hasOps = !!p.ops;
  useEffect(() => {
    const el = host.current;
    if (!el) return;
    let raf = 0;
    const later = () => {
      cancelAnimationFrame(raf);
      raf = requestAnimationFrame(measure);
    };
    const mo = new MutationObserver(later);
    mo.observe(el, {
      childList: true,
      subtree: true,
      attributes: true,
      attributeFilter: ["data-state", "style"],
    });
    const ro = new ResizeObserver(later);
    ro.observe(el);
    return () => {
      mo.disconnect();
      ro.disconnect();
      cancelAnimationFrame(raf);
    };
  }, [hasOps, measure, cycle, runIdx]);

  // The canvas follows the latest fill once the generation is over (the runtime needs the surface still).
  const canvas = useRef<HTMLDivElement>(null);
  const focusY = useMemo(() => {
    const last = p.events.filter((e) => e.t <= T && e.kind === "fill").pop();
    return last ? (rects[last.id]?.y ?? null) : null;
  }, [p.events, T, rects]);
  useEffect(() => {
    const el = canvas.current;
    if (!el || focusY == null || generating) return;
    const target = Math.max(0, focusY - el.clientHeight * 0.35);
    if (Math.abs(el.scrollTop - target) > 48)
      el.scrollTo({ top: target, behavior: "smooth" });
  }, [focusY, generating]);
  useEffect(() => {
    canvas.current?.scrollTo({ top: 0 });
  }, [cycle]);

  if (!run)
    return (
      <div className="grid flex-1 place-items-center font-mono text-[13px] text-muted-foreground">
        No recorded runs in src/data.
      </div>
    );

  const preEvent = run.events
    .filter(
      (e) => e.t <= T && !["frame", "op", "ops", "paint"].includes(e.kind),
    )
    .pop();
  const done = p.done && T >= endAt;
  const status = !p.ops
    ? "Waiting for the model"
    : generating
      ? "Drawing the layout"
      : done
        ? "Done"
        : "Streaming";

  return (
    <div className="bs-root flex min-h-0 flex-1 flex-col">
      <div className="flex flex-none flex-wrap items-center justify-between gap-x-4 gap-y-2 border-b border-border px-4 py-2.5 sm:px-6">
        <div className="flex min-w-0 flex-wrap items-baseline gap-x-3 gap-y-0.5">
          <h1 className="font-display text-[17px] font-bold tracking-tight">
            Watch a build
          </h1>
          <p className="text-[13.5px] text-muted-foreground">
            A recorded playground run, replayed: the layout is drawn first, then
            each component fills in as it arrives.
          </p>
        </div>
        <div className="flex flex-none items-center gap-2">
          <ViewportControls
            width={viewport.width}
            availWidth={viewport.availWidth}
            onChange={viewport.setWidth}
          />
          <WatchDesignSystemPicker />
        </div>
      </div>
      <section className="relative flex min-h-0 flex-1 flex-col">
        <div
          ref={canvas}
          className="bs-canvas relative min-h-0 flex-1 overflow-y-auto overflow-x-hidden"
        >
          {/* Desktop-first stage width (~992px inside max-w-[1040px]) so Full is strictly wider than Tablet (768px) and Mobile (375px). */}
          <div className="relative mx-auto w-full max-w-[1040px] px-6 pb-56 pt-12">
            <div className="relative">
              {p.ops ? (
                <ViewportFrame
                  width={viewport.width}
                  onWidthChange={viewport.setWidth}
                  onAvailWidthChange={viewport.setAvailWidth}
                >
                  <div
                    ref={host}
                    key={`${run.file}-${cycle}`}
                    className="relative"
                    style={
                      capped
                        ? {
                            maxHeight: "calc(100dvh - 376px)",
                            overflow: "hidden",
                          }
                        : undefined
                    }
                    // A recording, not a form: its table headers and inputs stay out of the tab order.
                    inert
                  >
                    {/* While the build plays, the whole recorded surface is in place so the runtime draws every part; paused or stepping shows exactly what had arrived. */}
                    <StaticSurface ops={shownOps!} />
                  </div>
                </ViewportFrame>
              ) : (
                <div className="grid h-[420px] place-items-center">
                  <div className="flex flex-col items-center gap-4 font-mono text-[13px] text-muted-foreground">
                    <Matrix />
                    <span>{preEvent?.label ?? "Prompt sent"}</span>
                  </div>
                </div>
              )}
            </div>
          </div>
        </div>

        <Controls
          runs={runs}
          runIdx={runIdx}
          onRun={pickRun}
          playing={playing}
          onToggle={() => {
            if (!playing && T >= endAt + HOLD - 50) {
              setT(start);
              setCycle((c) => c + 1);
            }
            setPlaying((v) => !v);
          }}
          onStep={step}
          speed={speed}
          onSpeed={setSpeed}
          progress={endAt > start ? (T - start) / (endAt - start) : 0}
          parts={`${p.parts.filter((x) => x.state === "filled").length} of ${finalCount} components`}
          status={status}
        />
      </section>
    </div>
  );
}

function Matrix() {
  return (
    <div className="t-matrix" aria-hidden>
      {Array.from({ length: 16 }, (_, i) => (
        <i
          key={i}
          style={
            { "--d": ((i % 4) + Math.floor(i / 4)) * 90 } as React.CSSProperties
          }
        />
      ))}
    </div>
  );
}

function Controls({
  runs,
  runIdx,
  onRun,
  playing,
  onToggle,
  onStep,
  speed,
  onSpeed,
  progress,
  parts,
  status,
}: {
  runs: RecordedRun[];
  runIdx: number;
  onRun: (i: number) => void;
  playing: boolean;
  onToggle: () => void;
  onStep: (d: 1 | -1) => void;
  speed: number;
  onSpeed: (s: number) => void;
  progress: number;
  parts: string;
  status: string;
}) {
  return (
    <div className="bs-controls relative flex h-12 flex-none items-center gap-3 border-t border-border px-4 font-mono text-[12.5px] max-[767px]:h-auto max-[767px]:flex-wrap max-[767px]:gap-2 max-[767px]:px-3 max-[767px]:py-2">
      <span
        className="bs-progress"
        style={{ transform: `scaleX(${Math.min(1, Math.max(0, progress))})` }}
        aria-hidden
      />
      <div className="relative min-w-0 max-w-[260px] max-[767px]:w-full max-[767px]:max-w-none">
        <select
          aria-label="Recorded run"
          value={runIdx}
          onChange={(e) => onRun(Number(e.target.value))}
          className={cn("bs-select w-full truncate pr-7", focusRing)}
        >
          {runs.map((r, i) => (
            <option key={r.file} value={i}>
              {r.prompt}
            </option>
          ))}
        </select>
        <ChevronDown
          className="pointer-events-none absolute right-2 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
          aria-hidden
        />
      </div>
      <span
        data-watch-status
        className="tabular-nums text-muted-foreground max-[767px]:w-full max-[767px]:text-[11.5px]"
      >
        {parts} <span className="bs-faint">·</span> {status}
      </span>
      <div className="ml-auto flex items-center gap-1 max-[767px]:ml-0">
        <button
          type="button"
          className={cn("bs-btn", focusRing)}
          aria-label="Step back one event"
          onClick={() => onStep(-1)}
        >
          <SkipBack className="size-3.5" />
        </button>
        <button
          type="button"
          className={cn("bs-btn", focusRing)}
          aria-label={playing ? "Pause" : "Play"}
          onClick={onToggle}
        >
          {playing ? (
            <Pause className="size-3.5" />
          ) : (
            <Play className="size-3.5" />
          )}
        </button>
        <button
          type="button"
          className={cn("bs-btn", focusRing)}
          aria-label="Step forward one event"
          onClick={() => onStep(1)}
        >
          <SkipForward className="size-3.5" />
        </button>
      </div>
      <div
        className="flex items-center gap-0.5 max-[767px]:ml-auto"
        role="group"
        aria-label="Speed"
      >
        {SPEEDS.map((s) => (
          <button
            key={s}
            type="button"
            className={cn("bs-speed", focusRing)}
            data-on={speed === s ? "true" : undefined}
            aria-pressed={speed === s}
            onClick={() => onSpeed(s)}
          >
            {s}x
          </button>
        ))}
      </div>
    </div>
  );
}
