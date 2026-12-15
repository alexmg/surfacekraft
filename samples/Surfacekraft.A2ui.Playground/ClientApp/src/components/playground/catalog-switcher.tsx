"use client";

import { useCallback } from "react";
import { Boxes, Braces } from "lucide-react";
import { CATALOG_CHOICES, useMode } from "@/components/app/providers";
import type { CatalogChoiceId } from "@/components/app/providers";
import { useAgent, useAguiClient } from "@/lib/agui-client";
import { runStore } from "@/lib/run-store";
import { cn } from "@/lib/utils";

const focusRing =
  "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--wb-violet-ring)]";

/**
 * Shared hook to switch between the `Playground` and `Code Analyzer` catalogs cleanly:
 * stops any in-flight run, resets thread messages, rotates the threadId, and updates the active catalog.
 */
export function useSwitchCatalog(onBeforeSwitch?: () => void) {
  const { catalogId, setCatalogId } = useMode();
  const { agent } = useAgent({ agentId: "default", updates: [] });
  const { client } = useAguiClient();

  return useCallback(
    (next: CatalogChoiceId) => {
      if (next === catalogId) return;
      onBeforeSwitch?.();
      const cur = runStore.current();
      if (cur?.status === "running") runStore.endRun(cur.id, "stopped");
      const live = client.getAgent("default") ?? agent;
      if (live?.isRunning) client.stopAgent({ agent: live });
      if (live) {
        live.setMessages([]);
        live.threadId = crypto.randomUUID();
      }
      setCatalogId(next);
    },
    [catalogId, setCatalogId, client, agent, onBeforeSwitch],
  );
}

const DISPLAY_LABEL_LANDING: Record<CatalogChoiceId, string> = {
  playground: "UI Playground",
  "code-analyzer": "Code Analyzer",
};

const DISPLAY_LABEL_COMPACT: Record<CatalogChoiceId, string> = {
  playground: "Playground",
  "code-analyzer": "Code Analyzer",
};

/**
 * Segmented catalog switcher placed prominently in the landing hero and the conversation column header
 * so both Playground UI generation and Code Analyzer .NET inspection are immediately discoverable.
 */
export function CatalogSwitcher({
  size = "landing",
  className,
}: {
  size?: "landing" | "compact";
  className?: string;
}) {
  const { catalogId } = useMode();
  const switchCatalog = useSwitchCatalog();
  const labels =
    size === "compact" ? DISPLAY_LABEL_COMPACT : DISPLAY_LABEL_LANDING;

  const onKeyDown = (e: React.KeyboardEvent<HTMLDivElement>) => {
    if (e.key !== "ArrowLeft" && e.key !== "ArrowRight") return;
    e.preventDefault();
    const idx = CATALOG_CHOICES.findIndex((c) => c.id === catalogId);
    const delta = e.key === "ArrowRight" ? 1 : -1;
    const next =
      CATALOG_CHOICES[
        (idx + delta + CATALOG_CHOICES.length) % CATALOG_CHOICES.length
      ];
    if (next) switchCatalog(next.id);
  };

  return (
    <div
      role="radiogroup"
      aria-label="Catalog workspace"
      data-wb-catalog-switcher
      onKeyDown={onKeyDown}
      className={cn(
        "inline-flex max-w-full flex-none items-center rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-surface)]",
        size === "landing"
          ? "gap-1 p-1 shadow-[0_6px_20px_-14px_var(--pg-shadow)]"
          : "gap-0.5 p-0.5",
        className,
      )}
    >
      {CATALOG_CHOICES.map((c) => {
        const selected = catalogId === c.id;
        const Icon = c.id === "code-analyzer" ? Braces : Boxes;
        return (
          <button
            key={c.id}
            type="button"
            role="radio"
            aria-checked={selected}
            tabIndex={selected ? 0 : -1}
            data-wb-catalog={c.id}
            title={c.hint}
            onClick={() => switchCatalog(c.id)}
            className={cn(
              "inline-flex items-center gap-1.5 rounded-[4px] border font-medium whitespace-nowrap transition-[background-color,color,border-color,box-shadow]",
              size === "landing"
                ? "h-8 px-3.5 text-[13px] max-[420px]:px-3 max-[420px]:text-[12.5px]"
                : "h-7 px-2.5 text-[12px] @max-[439px]:px-2",
              selected
                ? "border-[var(--pg-line)] bg-[var(--pg-panel)] text-foreground shadow-[0_1px_3px_-1px_var(--pg-shadow)] dark:border-[var(--pg-line-strong)] dark:bg-[var(--pg-raised)]"
                : "border-transparent text-[var(--pg-dim)] hover:text-foreground",
              focusRing,
            )}
          >
            <Icon
              className={cn(
                size === "landing" ? "size-3.5" : "size-3",
                selected ? "text-foreground" : "opacity-75",
              )}
              aria-hidden
            />
            <span>{labels[c.id]}</span>
          </button>
        );
      })}
    </div>
  );
}
