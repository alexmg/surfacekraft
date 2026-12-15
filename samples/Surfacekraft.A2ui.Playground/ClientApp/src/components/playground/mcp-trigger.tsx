"use client";

import { Plug } from "lucide-react";
import { serverAppliesToCatalog } from "@/lib/mcp-api";
import type { McpRegistrySnapshot } from "@/lib/mcp-api";
import { cn } from "@/lib/utils";
import { focusRing } from "./composer";

const landingTrigger =
  "inline-flex h-8 max-w-full items-center gap-2 rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-3 text-[12.5px] font-medium text-foreground shadow-[0_6px_20px_-14px_var(--pg-shadow)] transition-[border-color,background-color] hover:border-[var(--wb-violet-line)]";

const headerTrigger =
  "inline-flex h-8 flex-none items-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 text-[12.5px] font-medium text-foreground transition-[border-color,background-color] hover:border-[var(--pg-line-strong)] @max-[459px]:px-2";

/**
 * Compact pill button opening the MCP servers configuration drawer.
 * Displays live connection status and active server count for the selected catalog.
 */
export function McpTrigger({
  registry,
  catalogId,
  variant = "header",
  onClick,
}: {
  registry: McpRegistrySnapshot | null;
  catalogId: string;
  variant?: "landing" | "header";
  onClick: () => void;
}) {
  const servers = registry?.servers ?? [];
  const applicable = servers.filter(
    (s) => s.enabled && serverAppliesToCatalog(s.catalogScope, catalogId),
  );
  const readyCount = applicable.filter((s) => s.status === "ready").length;
  const connectingCount = applicable.filter(
    (s) => s.status === "connecting",
  ).length;
  const errorCount = applicable.filter((s) => s.status === "error").length;
  const totalTools = applicable
    .filter((s) => s.status === "ready")
    .reduce((sum, s) => sum + s.enabledToolCount, 0);

  const dotClass =
    connectingCount > 0
      ? "bg-[var(--wb-amber)] wb-pulse"
      : errorCount > 0 && readyCount === 0
        ? "bg-[var(--wb-red)]"
        : readyCount > 0
          ? "bg-[var(--pg-fixed)]"
          : "bg-[var(--pg-faint)]";

  const countText =
    applicable.length === 0
      ? "0"
      : errorCount > 0
        ? `${readyCount}/${applicable.length}`
        : String(readyCount);

  const title =
    applicable.length === 0
      ? "Configure MCP servers for this catalog"
      : `${readyCount} of ${applicable.length} MCP server${applicable.length === 1 ? "" : "s"} connected (${totalTools} active tool${totalTools === 1 ? "" : "s"})`;

  return (
    <button
      type="button"
      onClick={onClick}
      data-mcp-trigger
      aria-label={`MCP servers (${title})`}
      title={title}
      className={cn(
        variant === "landing" ? landingTrigger : headerTrigger,
        focusRing,
      )}
    >
      <span
        aria-hidden
        className={cn("size-2 flex-none rounded-full", dotClass)}
      />
      <Plug
        aria-hidden
        className="size-3.5 flex-none text-[var(--pg-dim)]"
      />
      <span className={variant === "header" ? "hidden @[460px]:inline" : undefined}>
        MCP
      </span>
      <span
        className={cn(
          "rounded-[4px] border px-1.5 py-0 font-mono text-[11px] tabular-nums",
          variant === "header" && "hidden @[410px]:inline",
          errorCount > 0
            ? "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] text-[var(--wb-red)]"
            : "border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-dim)]",
        )}
      >
        {countText}
      </span>
    </button>
  );
}
