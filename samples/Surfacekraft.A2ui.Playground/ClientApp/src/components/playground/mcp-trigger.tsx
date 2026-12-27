"use client";

import { Plug } from "lucide-react";
import type { Rail } from "@/components/app/providers";
import { serverAppliesToCatalog } from "@/lib/mcp-api";
import type { McpRegistrySnapshot } from "@/lib/mcp-api";
import { cn } from "@/lib/utils";
import { focusRing } from "./composer";

const landingTrigger =
  "inline-flex h-8 max-w-full items-center gap-2 rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-3 text-[12.5px] font-medium text-foreground shadow-[0_6px_20px_-14px_var(--pg-shadow)] transition-[border-color,background-color] hover:border-[var(--wb-violet-line)]";

const headerTrigger =
  "inline-flex h-8 flex-none items-center justify-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 text-[12.5px] font-medium text-foreground transition-[border-color,background-color] hover:border-[var(--pg-line-strong)] @max-[459px]:px-2";

/**
 * Compact pill button opening the MCP servers configuration drawer.
 * Displays live connection status and active server count for the selected catalog and rail.
 */
export function McpTrigger({
  registry,
  catalogId,
  rail = "a2ui",
  variant = "header",
  onClick,
}: {
  registry: McpRegistrySnapshot | null;
  catalogId: string;
  rail?: Rail;
  variant?: "landing" | "header";
  onClick: () => void;
}) {
  const servers = registry?.servers ?? [];
  const applicable = servers.filter(
    (s) => s.enabled && serverAppliesToCatalog(s.catalogScope, catalogId),
  );
  const otherReady = servers.filter(
    (s) =>
      s.enabled &&
      s.status === "ready" &&
      !serverAppliesToCatalog(s.catalogScope, catalogId),
  );
  const readyServers = applicable.filter((s) => s.status === "ready");
  const connectingCount = applicable.filter(
    (s) => s.status === "connecting",
  ).length;
  const errorCount = applicable.filter((s) => s.status === "error").length;

  const includeMcpApps = rail === "mcp-apps" || rail === "auto";
  const activeReadyServers = readyServers.filter((s) =>
    s.tools.some((t) => t.enabled && (includeMcpApps || !t.uiResourceUri)),
  );
  const isolatedMcpAppServers = readyServers.filter(
    (s) =>
      !activeReadyServers.includes(s) &&
      s.tools.some((t) => t.enabled && Boolean(t.uiResourceUri)),
  );
  const activeReadyCount = activeReadyServers.length;
  const activeTools = activeReadyServers.reduce((sum, s) => {
    const count = s.tools.filter(
      (t) => t.enabled && (includeMcpApps || !t.uiResourceUri),
    ).length;
    return sum + count;
  }, 0);
  const mcpAppCount = readyServers.reduce(
    (sum, s) =>
      sum + s.tools.filter((t) => t.enabled && Boolean(t.uiResourceUri)).length,
    0,
  );

  const dotClass =
    connectingCount > 0
      ? "bg-[var(--wb-amber)] wb-pulse"
      : errorCount > 0 && activeReadyCount === 0
        ? "bg-[var(--wb-red)]"
        : activeReadyCount > 0
          ? "bg-[var(--pg-fixed)]"
          : "bg-[var(--pg-faint)]";

  const countText =
    applicable.length === 0
      ? "0"
      : errorCount > 0
        ? `${activeReadyCount}/${applicable.length}`
        : String(activeReadyCount);

  const scopeLabel = catalogId === "code-analyzer" ? "Code Analyzer" : "UI Playground";
  const toolSummary =
    rail === "mcp-apps"
      ? `${activeTools} tool${activeTools === 1 ? "" : "s"} · ${mcpAppCount} MCP App${mcpAppCount === 1 ? "" : "s"}`
      : !includeMcpApps && mcpAppCount > 0
        ? `${activeTools} active tool${activeTools === 1 ? "" : "s"} in A2UI · ${mcpAppCount} MCP App${mcpAppCount === 1 ? "" : "s"} isolated to MCP Apps`
        : `${activeTools} active tool${activeTools === 1 ? "" : "s"}`;
  const isolatedNote =
    isolatedMcpAppServers.length > 0
      ? ` (${isolatedMcpAppServers.map((s) => s.name).join(", ")} active on MCP Apps rail)`
      : "";
  const otherNote =
    otherReady.length > 0
      ? ` · ${otherReady.length} other connected in another scope (${otherReady.map((s) => s.name).join(", ")})`
      : "";

  const title =
    applicable.length === 0
      ? `No MCP servers scoped to ${scopeLabel}${otherNote}`
      : activeReadyCount === 0 && isolatedMcpAppServers.length > 0
        ? `0 active MCP servers for ${scopeLabel} in A2UI (${toolSummary})${isolatedNote}${otherNote}`
        : `${activeReadyCount} of ${applicable.length} MCP server${applicable.length === 1 ? "" : "s"} active for ${scopeLabel} (${toolSummary})${isolatedNote}${otherNote}`;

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
