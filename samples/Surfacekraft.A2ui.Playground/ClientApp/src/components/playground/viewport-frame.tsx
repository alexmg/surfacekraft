"use client";

import { useEffect, useRef, useState } from "react";
import type { KeyboardEvent, PointerEvent, ReactNode } from "react";
import { Monitor, Smartphone, Tablet } from "lucide-react";
import { cn, focusRing } from "@/lib/utils";

/**
 * Target width for the rendered preview surface inside a desktop stage.
 * `null` means full available width (`100%`); a number constrains the stage to that CSS pixel width.
 */
export type ViewportSize = number | null;

export const VIEWPORT_PRESETS: ReadonlyArray<{
  id: "mobile" | "tablet" | "full";
  label: string;
  width: ViewportSize;
  hint: string;
}> = [
  { id: "mobile", label: "Mobile", width: 375, hint: "Phone viewport (375px)" },
  { id: "tablet", label: "Tablet", width: 768, hint: "Tablet viewport (768px)" },
  { id: "full", label: "Full", width: null, hint: "Full stage width (100%)" },
];

const MIN_WIDTH = 320;
const SNAP_THRESHOLD = 10;

function presetIdOf(width: ViewportSize): "mobile" | "tablet" | "full" | null {
  if (width === null) return "full";
  if (width === 375) return "mobile";
  if (width === 768) return "tablet";
  return null;
}

function sizeCaption(width: ViewportSize, clamped = false): string {
  if (width === null) return "Full";
  if (clamped) return `${width}px · max`;
  if (width === 375) return "375px · Mobile";
  if (width === 768) return "768px · Tablet";
  return `${width}px`;
}

/** Shared state hook keeping `ViewportControls` and `ViewportFrame` synced on the stage's available width. */
export function useViewportState(initial: ViewportSize = null) {
  const [width, setWidth] = useState<ViewportSize>(initial);
  const [availWidth, setAvailWidth] = useState<number>(0);
  return { width, setWidth, availWidth, setAvailWidth };
}

/**
 * Compact desktop viewport preset switcher (`Mobile 375px` | `Tablet 768px` | `Full`)
 * plus a tabular-nums pixel readout (synced to the clamped applied width) that resets to Full on click.
 */
export function ViewportControls({
  width,
  onChange,
  availWidth,
  compact = false,
  className,
}: {
  width: ViewportSize;
  onChange: (next: ViewportSize) => void;
  /** Available stage width reported by `ViewportFrame` so clamped readouts match the rendered frame truthfully. */
  availWidth?: number;
  compact?: boolean;
  className?: string;
}) {
  const activePreset = presetIdOf(width);
  const maxWidth =
    availWidth && availWidth > 0 ? Math.max(MIN_WIDTH, availWidth) : null;
  const appliedWidth =
    width !== null
      ? maxWidth !== null
        ? Math.min(Math.max(width, MIN_WIDTH), maxWidth)
        : Math.max(width, MIN_WIDTH)
      : null;
  const clamped =
    width !== null && appliedWidth !== null && appliedWidth < width;

  const onKeyDown = (e: KeyboardEvent<HTMLDivElement>) => {
    const curIdx = VIEWPORT_PRESETS.findIndex((p) => p.id === activePreset);
    const baseIdx = curIdx >= 0 ? curIdx : 2;
    let nextIdx = -1;
    if (e.key === "ArrowRight") nextIdx = (baseIdx + 1) % VIEWPORT_PRESETS.length;
    else if (e.key === "ArrowLeft")
      nextIdx = (baseIdx - 1 + VIEWPORT_PRESETS.length) % VIEWPORT_PRESETS.length;
    else if (e.key === "Home") nextIdx = 0;
    else if (e.key === "End") nextIdx = VIEWPORT_PRESETS.length - 1;
    else return;
    e.preventDefault();
    const next = VIEWPORT_PRESETS[nextIdx];
    if (!next) return;
    onChange(next.width);
    e.currentTarget
      .querySelector<HTMLElement>(`[data-viewport-preset="${next.id}"]`)
      ?.focus();
  };

  return (
    <div
      className={cn("inline-flex flex-none items-center gap-1.5", className)}
      data-viewport-controls
    >
      <div
        role="radiogroup"
        aria-label="Preview viewport width"
        onKeyDown={onKeyDown}
        className="inline-flex items-center gap-0.5 rounded-[6px] border border-[var(--pg-line,var(--border))] bg-[var(--pg-surface,var(--secondary))] p-0.5"
      >
        {VIEWPORT_PRESETS.map((preset) => {
          const selected = activePreset === preset.id;
          const Icon =
            preset.id === "mobile"
              ? Smartphone
              : preset.id === "tablet"
                ? Tablet
                : Monitor;
          return (
            <button
              key={preset.id}
              type="button"
              role="radio"
              aria-checked={selected}
              aria-label={preset.hint}
              title={preset.hint}
              tabIndex={selected || (activePreset === null && preset.id === "full") ? 0 : -1}
              data-viewport-preset={preset.id}
              onClick={() => onChange(preset.width)}
              className={cn(
                "inline-flex items-center justify-center gap-1 rounded-[4px] border font-medium transition-colors",
                compact ? "h-6 px-1.5 text-[11px]" : "h-7 px-2 text-[11.5px]",
                selected
                  ? "border-[var(--pg-line,var(--border))] bg-[var(--pg-panel,var(--card))] text-foreground shadow-xs dark:border-[var(--pg-line-strong,var(--border))] dark:bg-[var(--pg-raised,var(--background))]"
                  : "border-transparent text-[var(--pg-dim,var(--muted-foreground))] hover:text-foreground",
                focusRing,
              )}
            >
              <Icon className="size-3.5 flex-none" aria-hidden />
              {!compact ? (
                <span className="hidden lg:inline">{preset.label}</span>
              ) : null}
            </button>
          );
        })}
      </div>
      {appliedWidth !== null ? (
        <button
          type="button"
          onClick={() => onChange(null)}
          title={
            clamped
              ? `Clamped to available stage width (${appliedWidth}px of ${width}px). Click to reset to full width.`
              : "Reset viewport to full width"
          }
          data-viewport-readout
          data-viewport-clamped={clamped || undefined}
          className={cn(
            "inline-flex items-center rounded-[4px] border border-[var(--wb-blue-line,var(--border))] bg-[var(--wb-blue-wash,var(--secondary))] px-1.5 font-mono text-[11px] tabular-nums text-[var(--wb-blue,var(--foreground))] transition-opacity hover:opacity-85",
            compact ? "h-6" : "h-7",
            focusRing,
          )}
        >
          {appliedWidth}px{clamped ? " (max)" : ""}
        </button>
      ) : null}
    </div>
  );
}

/**
 * Resizable desktop stage wrapper for previewing A2UI surfaces (via CSS container queries)
 * as well as Intelligent UI and MCP App iframes at phone, tablet, custom, or full desktop widths.
 */
export function ViewportFrame({
  width,
  onWidthChange,
  onAvailWidthChange,
  minWidth = MIN_WIDTH,
  framed = true,
  className,
  children,
}: {
  width: ViewportSize;
  onWidthChange: (next: ViewportSize) => void;
  /** Called whenever the outer stage width changes so `ViewportControls` displays the exact applied width. */
  onAvailWidthChange?: (availWidth: number) => void;
  minWidth?: number;
  /** When false, renders without the outer device border chrome when constrained. */
  framed?: boolean;
  className?: string;
  children: ReactNode;
}) {
  const outerRef = useRef<HTMLDivElement>(null);
  const frameRef = useRef<HTMLDivElement>(null);
  const onAvailRef = useRef(onAvailWidthChange);
  onAvailRef.current = onAvailWidthChange;
  const [availWidth, setAvailWidth] = useState<number>(0);
  const [dragging, setDragging] = useState(false);

  useEffect(() => {
    const el = outerRef.current;
    if (!el || typeof ResizeObserver === "undefined") return;
    const update = () => {
      const next = Math.floor(el.clientWidth);
      setAvailWidth(next);
      onAvailRef.current?.(next);
    };
    update();
    const ro = new ResizeObserver(update);
    ro.observe(el);
    return () => ro.disconnect();
  }, []);

  const constrained = width !== null;
  const maxWidth = availWidth > 0 ? Math.max(minWidth, availWidth) : 1440;
  const appliedWidth = constrained
    ? Math.min(Math.max(width, minWidth), maxWidth)
    : null;
  const clamped =
    constrained && appliedWidth !== null && appliedWidth < width;

  const dragStart = useRef<{ x: number; startW: number; centered: boolean } | null>(
    null,
  );

  const onHandlePointerDown = (e: PointerEvent<HTMLButtonElement>) => {
    if (e.button !== 0) return;
    e.preventDefault();
    const curW =
      appliedWidth ??
      Math.round(frameRef.current?.getBoundingClientRect().width ?? maxWidth);
    dragStart.current = {
      x: e.clientX,
      startW: curW,
      centered: constrained,
    };
    setDragging(true);
    e.currentTarget.setPointerCapture(e.pointerId);
  };

  const onHandlePointerMove = (e: PointerEvent<HTMLButtonElement>) => {
    const s = dragStart.current;
    if (!s) return;
    const dx = e.clientX - s.x;
    // Centered frame grows symmetrically on both edges, so 2x keeps the right edge tracking the cursor.
    const raw = Math.round(s.startW + dx * (s.centered ? 2 : 1));
    if (availWidth > 0 && raw >= availWidth - 16) {
      onWidthChange(null);
      return;
    }
    let next = Math.max(minWidth, Math.min(raw, maxWidth));
    if (Math.abs(next - 375) <= SNAP_THRESHOLD) next = 375;
    else if (Math.abs(next - 768) <= SNAP_THRESHOLD) next = 768;
    onWidthChange(next);
  };

  const onHandlePointerUp = (e: PointerEvent<HTMLButtonElement>) => {
    if (!dragStart.current) return;
    dragStart.current = null;
    setDragging(false);
    if (e.currentTarget.hasPointerCapture(e.pointerId)) {
      e.currentTarget.releasePointerCapture(e.pointerId);
    }
  };

  const onHandleKeyDown = (e: KeyboardEvent<HTMLButtonElement>) => {
    const step = e.shiftKey ? 64 : 16;
    const cur = appliedWidth ?? maxWidth;
    if (e.key === "ArrowLeft") {
      e.preventDefault();
      onWidthChange(Math.max(minWidth, cur - step));
    } else if (e.key === "ArrowRight") {
      e.preventDefault();
      const next = cur + step;
      onWidthChange(next >= maxWidth - 8 ? null : next);
    } else if (e.key === "Home") {
      e.preventDefault();
      onWidthChange(375);
    } else if (e.key === "End") {
      e.preventDefault();
      onWidthChange(null);
    }
  };

  const mode =
    width === null
      ? "full"
      : width <= 420
        ? "mobile"
        : width <= 820
          ? "tablet"
          : "custom";

  return (
    <div ref={outerRef} className={cn("relative w-full min-w-0", className)}>
      <div
        ref={frameRef}
        data-viewport-frame
        data-viewport-mode={mode}
        style={appliedWidth !== null ? { width: `${appliedWidth}px` } : undefined}
        className={cn(
          "group/vp relative max-w-full",
          constrained ? "mx-auto" : "w-full",
          constrained &&
            framed &&
            "rounded-[10px] border border-[var(--pg-line-strong,var(--border))] bg-[var(--pg-bg,var(--background))]/40 p-3 shadow-[0_12px_32px_-18px_var(--pg-shadow,rgba(0,0,0,0.4))]",
          dragging && "select-none",
        )}
      >
        {constrained && framed ? (
          <div
            data-viewport-ruler
            className="mb-2 flex items-center justify-between gap-2 border-b border-[var(--pg-line,var(--border))] pb-1.5 font-mono text-[11px] text-[var(--pg-dim,var(--muted-foreground))] tabular-nums"
          >
            <span>{sizeCaption(appliedWidth, clamped)}</span>
            {clamped ? (
              <span className="text-[var(--pg-faint,var(--muted-foreground))]">
                stage limit
              </span>
            ) : null}
          </div>
        ) : null}

        <div className="@container w-full min-w-0">{children}</div>

        {/* Right-edge drag handle for interactive width testing */}
        <button
          type="button"
          role="separator"
          aria-orientation="vertical"
          aria-label="Drag to resize preview viewport width (double-click for full width)"
          aria-valuemin={minWidth}
          aria-valuemax={maxWidth}
          aria-valuenow={appliedWidth ?? maxWidth}
          title="Drag to resize preview width (double-click to reset)"
          data-viewport-handle
          onPointerDown={onHandlePointerDown}
          onPointerMove={onHandlePointerMove}
          onPointerUp={onHandlePointerUp}
          onPointerCancel={onHandlePointerUp}
          onDoubleClick={() => onWidthChange(null)}
          onKeyDown={onHandleKeyDown}
          className={cn(
            "absolute -right-3 top-1/2 z-10 flex h-14 w-6 -translate-y-1/2 cursor-ew-resize items-center justify-center rounded-full transition-opacity",
            constrained || dragging
              ? "opacity-95"
              : "opacity-40 hover:opacity-100 group-hover/vp:opacity-85 focus-visible:opacity-100",
            focusRing,
          )}
        >
          <span
            aria-hidden
            className={cn(
              "h-8 w-1 rounded-full transition-colors",
              dragging
                ? "bg-[var(--wb-blue,#38bdf8)]"
                : "bg-[var(--pg-line-strong,var(--border))] hover:bg-[var(--wb-blue,#38bdf8)]",
            )}
          />
        </button>
      </div>
    </div>
  );
}
