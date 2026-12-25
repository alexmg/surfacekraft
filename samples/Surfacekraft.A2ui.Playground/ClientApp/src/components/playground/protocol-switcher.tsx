"use client";

import { AppWindow, Boxes, Compass, Sparkles } from "lucide-react";
import { RAIL_CHOICES, useMode } from "@/components/app/providers";
import type { Rail } from "@/components/app/providers";
import { cn } from "@/lib/utils";

const focusRing =
  "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--wb-violet-ring)]";

const RAIL_ICON: Record<Rail, typeof Boxes> = {
  a2ui: Boxes,
  "intelligent-ui": Sparkles,
  "mcp-apps": AppWindow,
  auto: Compass,
};

/**
 * Top-level Protocol Labs switcher (`A2UI` | `Intelligent UI` | `MCP Apps` | `Auto`) placed in the
 * landing hero and conversation header so developers can cleanly isolate and compare each protocol.
 */
export function ProtocolSwitcher({
  size = "landing",
  className,
}: {
  size?: "landing" | "compact";
  className?: string;
}) {
  const { rail, setRail } = useMode();

  const onKeyDown = (e: React.KeyboardEvent<HTMLDivElement>) => {
    if (e.key !== "ArrowLeft" && e.key !== "ArrowRight") return;
    e.preventDefault();
    const idx = RAIL_CHOICES.findIndex((r) => r.id === rail);
    const delta = e.key === "ArrowRight" ? 1 : -1;
    const next =
      RAIL_CHOICES[(idx + delta + RAIL_CHOICES.length) % RAIL_CHOICES.length];
    if (next) setRail(next.id);
  };

  return (
    <div
      role="radiogroup"
      aria-label="Protocol lab"
      data-wb-protocol-switcher
      onKeyDown={onKeyDown}
      className={cn(
        "inline-flex max-w-full flex-none items-center overflow-x-auto rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-surface)] [scrollbar-width:none]",
        size === "landing"
          ? "gap-1 p-1 shadow-[0_6px_20px_-14px_var(--pg-shadow)]"
          : "gap-0.5 p-0.5",
        className,
      )}
    >
      {RAIL_CHOICES.map((r) => {
        const selected = rail === r.id;
        const Icon = RAIL_ICON[r.id];
        return (
          <button
            key={r.id}
            type="button"
            role="radio"
            aria-checked={selected}
            tabIndex={selected ? 0 : -1}
            data-wb-protocol={r.id}
            title={r.hint}
            onClick={() => setRail(r.id)}
            className={cn(
              "inline-flex items-center gap-1.5 rounded-[4px] border font-medium whitespace-nowrap transition-[background-color,color,border-color,box-shadow]",
              size === "landing"
                ? "h-8 px-3 text-[13px] max-[480px]:px-2.5 max-[480px]:text-[12px]"
                : "h-7 px-2 text-[12px] @max-[439px]:px-1.5",
              selected
                ? "border-[var(--pg-line)] bg-[var(--pg-panel)] text-foreground shadow-[0_1px_3px_-1px_var(--pg-shadow)] dark:border-[var(--pg-line-strong)] dark:bg-[var(--pg-raised)]"
                : "border-transparent text-[var(--pg-dim)] hover:text-foreground",
              focusRing,
            )}
          >
            <Icon
              className={cn(
                size === "landing" ? "size-3.5" : "size-3",
                selected ? "text-[var(--wb-blue)]" : "opacity-75",
              )}
              aria-hidden
            />
            <span>{r.shortLabel}</span>
          </button>
        );
      })}
    </div>
  );
}
