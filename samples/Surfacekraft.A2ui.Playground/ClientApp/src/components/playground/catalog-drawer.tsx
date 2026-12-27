"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState } from "react";
import { Dialog as DialogPrimitive } from "radix-ui";
import { ArrowUpRight, BookOpen, Check, Copy, Search, X } from "lucide-react";
import { useMode } from "@/components/app/providers";
import {
  isCodeAnalyzerComponentName,
  isComponentName,
} from "@/components/docs/catalog-index";
import { copyText } from "@/lib/copy-text";
import { cn } from "@/lib/utils";
import { focusRing } from "./composer";

type CatalogPromptVariant = {
  snippet: string;
  charCount?: number;
  chars?: number;
};

type CatalogComponentInfo = {
  name: string;
  description?: string | null;
  isMacro: boolean;
};

type CatalogMacroInfo = {
  name: string;
  description?: string | null;
  parameters: Array<{ name: string; kind: string; required: boolean }>;
};

type CatalogInspectionEntry = {
  id: string;
  name: string;
  catalogId: string;
  protocolVersion: string;
  description: string;
  componentCount: number;
  macroCount: number;
  prunedComponents: string[];
  macros: CatalogMacroInfo[];
  components: CatalogComponentInfo[];
  prompts: {
    express: CatalogPromptVariant;
    json: CatalogPromptVariant;
  };
};

type CatalogInspectionPayload = {
  activeCatalogId: string;
  catalogs: CatalogInspectionEntry[];
};

type McpStatusPayload = {
  status: "disabled" | "starting" | "ready" | "unavailable";
  statusMessage?: string | null;
  activeWorkspace?: { name: string; projectCount?: number | null } | null;
};

let cachedCatalogPayload: CatalogInspectionPayload | null = null;

const PRESET_LABEL: Record<string, string> = {
  "playground-inference": "Playground (Inference)",
  "playground-transport": "Playground (Transport)",
  "code-analyzer-inference": "Code Analyzer (Inference)",
  "code-analyzer-transport": "Code Analyzer (Transport)",
  "basic-v1": "Basic v1.0",
};

function presetLabelFor(cat: CatalogInspectionEntry): string {
  if (PRESET_LABEL[cat.id]) return PRESET_LABEL[cat.id];
  return cat.name.replace(" (Bundled)", "").replace("Catalog ", "");
}

/**
 * Modal drawer inspecting the backend's active `CatalogConfig` entries
 * (Playground Inference vs. Transport, Code Analyzer v1, and Bundled Basic v1.0),
 * active/pruned macros, searchable components, and generated Express / DirectJson `PromptSnippet`s.
 */
export function CatalogDrawer({
  open,
  onOpenChange,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
}) {
  const { catalogId } = useMode();
  const [payload, setPayload] = useState<CatalogInspectionPayload | null>(
    cachedCatalogPayload,
  );
  const [mcpStatus, setMcpStatus] = useState<McpStatusPayload | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [selectedId, setSelectedId] = useState<string>(() =>
    catalogId === "code-analyzer"
      ? "code-analyzer-inference"
      : "playground-inference",
  );
  const [section, setSection] = useState<"catalog" | "prompt">("catalog");
  const [promptFormat, setPromptFormat] = useState<"express" | "json">(
    "express",
  );
  const [query, setQuery] = useState("");
  const [copied, setCopied] = useState(false);
  const closeBtn = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!open) return;
    setSelectedId(
      catalogId === "code-analyzer"
        ? "code-analyzer-inference"
        : "playground-inference",
    );
  }, [open, catalogId]);

  useEffect(() => {
    if (!open) return;
    const ctl = new AbortController();
    fetch("/api/code-analyzer/workspace", {
      cache: "no-store",
      signal: ctl.signal,
    })
      .then(async (res) => {
        if (!res.ok) return;
        setMcpStatus((await res.json()) as McpStatusPayload);
      })
      .catch(() => {});
    return () => ctl.abort();
  }, [open]);

  useEffect(() => {
    if (!open || cachedCatalogPayload) return;
    const ctl = new AbortController();
    setLoading(true);
    setError(null);
    fetch("/api/catalog", { cache: "no-store", signal: ctl.signal })
      .then(async (res) => {
        if (!res.ok) throw new Error(`HTTP ${res.status}`);
        const data = (await res.json()) as CatalogInspectionPayload;
        cachedCatalogPayload = data;
        setPayload(data);
        setLoading(false);
      })
      .catch((err: Error) => {
        if (err.name === "AbortError") return;
        setError(err.message || "Failed to load catalog inspection.");
        setLoading(false);
      });
    return () => ctl.abort();
  }, [open]);

  const active = useMemo(() => {
    if (!payload?.catalogs.length) return null;
    return (
      payload.catalogs.find((c) => c.id === selectedId) ?? payload.catalogs[0]
    );
  }, [payload, selectedId]);

  const filteredComponents = useMemo(() => {
    if (!active) return [];
    const q = query.trim().toLowerCase();
    if (!q) return active.components;
    return active.components.filter(
      (c) =>
        c.name.toLowerCase().includes(q) ||
        (c.description?.toLowerCase().includes(q) ?? false),
    );
  }, [active, query]);

  const snippetVariant = active
    ? promptFormat === "express"
      ? active.prompts.express
      : active.prompts.json
    : null;

  const openerRef = useRef<HTMLElement | null>(null);
  const prevOpenRef = useRef(false);
  if (open && !prevOpenRef.current && typeof document !== "undefined") {
    const activeEl = document.activeElement;
    openerRef.current =
      activeEl instanceof HTMLElement && activeEl !== document.body
        ? activeEl
        : null;
  }
  prevOpenRef.current = open;

  const portalContainer =
    typeof document !== "undefined"
      ? (document.querySelector<HTMLElement>(".pg-root") ?? undefined)
      : undefined;

  return (
    <DialogPrimitive.Root open={open} onOpenChange={onOpenChange}>
      <DialogPrimitive.Portal container={portalContainer}>
        <DialogPrimitive.Overlay className="wb-backdrop fixed inset-0 z-50 bg-black/45 backdrop-blur-[2px]" />
        <DialogPrimitive.Content
          data-catalog-drawer
          tabIndex={-1}
          onOpenAutoFocus={(e) => {
            e.preventDefault();
            (e.currentTarget as HTMLElement).focus();
          }}
          onCloseAutoFocus={(e) => {
            const target = openerRef.current;
            openerRef.current = null;
            if (target?.isConnected) {
              e.preventDefault();
              target.focus();
            }
          }}
          className="wb-dialog fixed left-1/2 top-1/2 z-50 flex max-h-[min(86vh,780px)] w-[calc(100vw-2rem)] max-w-[820px] -translate-x-1/2 -translate-y-1/2 flex-col overflow-hidden rounded-[10px] border border-[var(--pg-line-strong)] bg-[var(--pg-bg)] text-foreground shadow-[0_24px_60px_-20px_var(--pg-shadow)] outline-none"
        >
          {/* Header */}
          <div className="flex flex-none flex-wrap items-center justify-between gap-3 border-b border-[var(--pg-line)] bg-[var(--pg-panel)] px-5 py-3.5">
            <div className="flex min-w-0 items-center gap-2.5">
              <span className="flex size-8 flex-none items-center justify-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-dim)]">
                <BookOpen className="size-4" aria-hidden />
              </span>
              <div className="min-w-0">
                <DialogPrimitive.Title
                  id="catalog-inspector-title"
                  className="truncate font-display text-[15px] font-semibold tracking-[-0.01em]"
                >
                  Catalog &amp; Prompt Inspector
                </DialogPrimitive.Title>
                <DialogPrimitive.Description className="truncate font-mono text-[11.5px] text-[var(--pg-dim)]">
                  {active
                    ? `${active.catalogId} · A2UI ${active.protocolVersion}`
                    : "Surfacekraft.A2ui.AgentSdk CatalogConfig & PromptGenerator"}
                </DialogPrimitive.Description>
              </div>
            </div>

          <div className="ml-auto flex items-center gap-2">
            {payload ? (
              <div
                role="radiogroup"
                aria-label="Inspector view"
                className="flex flex-none items-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] p-0.5"
              >
                {(
                  [
                    ["catalog", "Components"],
                    ["prompt", "PromptSnippet"],
                  ] as const
                ).map(([id, label]) => (
                  <button
                    key={id}
                    type="button"
                    role="radio"
                    aria-checked={section === id}
                    onClick={() => setSection(id)}
                    className={cn(
                      "rounded-[4px] px-2.5 py-0.5 text-[12px] font-medium transition-colors",
                      section === id
                        ? "bg-[var(--pg-raised)] text-foreground"
                        : "text-muted-foreground hover:text-foreground",
                      focusRing,
                    )}
                  >
                    {label}
                  </button>
                ))}
              </div>
            ) : null}
            <button
              ref={closeBtn}
              type="button"
              onClick={() => onOpenChange(false)}
              aria-label="Close catalog inspector"
              className={cn(
                "inline-flex size-8 flex-none items-center justify-center rounded-[6px] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground",
                focusRing,
              )}
            >
              <X className="size-4" aria-hidden />
            </button>
          </div>
        </div>

        {/* Catalog Preset Bar */}
        {payload ? (
          <div className="flex flex-none items-center border-b border-[var(--pg-line)] bg-[var(--pg-surface)] px-5 py-2">
            <div
              className="flex min-w-0 flex-1 flex-wrap items-center gap-1"
              role="radiogroup"
              aria-label="Catalog preset"
            >
              {payload.catalogs.map((cat) => {
                const isSelected = active?.id === cat.id;
                const isWorkbenchActive =
                  cat.id ===
                  (catalogId === "code-analyzer"
                    ? "code-analyzer-inference"
                    : "playground-inference");
                return (
                  <button
                    key={cat.id}
                    type="button"
                    role="radio"
                    aria-checked={isSelected}
                    title={cat.name}
                    onClick={() => setSelectedId(cat.id)}
                    className={cn(
                      "inline-flex flex-none items-center gap-1.5 whitespace-nowrap rounded-[6px] border px-2.5 py-1 text-[12px] font-medium transition-colors",
                      isSelected
                        ? "border-[var(--pg-line-strong)] bg-[var(--pg-panel)] text-foreground shadow-[0_1px_2px_var(--pg-shadow)]"
                        : "border-transparent text-[var(--pg-dim)] hover:text-foreground",
                      focusRing,
                    )}
                  >
                    {isWorkbenchActive ? (
                      <span
                        className="size-1.5 flex-none rounded-full bg-[var(--pg-fixed)]"
                        title="Active in workbench"
                        aria-hidden
                      />
                    ) : null}
                    <span>{presetLabelFor(cat)}</span>
                  </button>
                );
              })}
            </div>
          </div>
        ) : null}

        {/* Body */}
        <div className="wb-scroll min-h-0 flex-1 overflow-y-auto p-5">
          {loading ? (
            <p className="font-mono text-[12.5px] text-[var(--pg-dim)]">
              Loading catalogs from GET /api/catalog…
            </p>
          ) : error ? (
            <p className="text-[13px] text-[var(--wb-red)]">{error}</p>
          ) : active && section === "catalog" ? (
            <div className="space-y-4">
              <div className="rounded-[10px] border border-[var(--pg-line)] bg-[var(--pg-panel)] p-3.5">
                <p className="text-[13px] leading-snug text-foreground/90">
                  {active.description}
                </p>
                <div className="mt-2.5 flex flex-wrap items-center gap-2 font-mono text-[11.5px] text-[var(--pg-dim)] tabular-nums">
                  <span className="rounded-[4px] border border-[var(--pg-line)] px-2 py-0.5 text-foreground">
                    {active.componentCount} components
                  </span>
                  <span className="rounded-[4px] border border-[var(--pg-line)] px-2 py-0.5">
                    {active.macroCount}{" "}
                    {active.macroCount === 1 ? "macro" : "macros"}
                  </span>
                  {active.prunedComponents.length > 0 ? (
                    <span className="rounded-[4px] border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-2 py-0.5 text-[var(--wb-amber)]">
                      Pruned: {active.prunedComponents.join(", ")}
                    </span>
                  ) : null}
                  {active.id.startsWith("code-analyzer-") && mcpStatus ? (
                    <span
                      data-mcp-readiness={mcpStatus.status}
                      className={cn(
                        "rounded-[4px] border px-2 py-0.5",
                        mcpStatus.status === "ready"
                          ? "border-[color-mix(in_srgb,var(--pg-fixed)_38%,transparent)] bg-[color-mix(in_srgb,var(--pg-fixed)_10%,transparent)] text-[var(--pg-fixed)]"
                          : mcpStatus.status === "starting"
                            ? "border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]"
                            : "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] text-[var(--wb-red)]",
                      )}
                      title={mcpStatus.statusMessage ?? undefined}
                    >
                      MCP: {mcpStatus.status}
                      {mcpStatus.activeWorkspace
                        ? ` · ${mcpStatus.activeWorkspace.name}`
                        : ""}
                    </span>
                  ) : null}
                </div>
              </div>

              {active.macros.length > 0 ? (
                <div className="space-y-2">
                  <h3 className="text-[12.5px] font-medium text-[var(--pg-dim)]">
                    Server-side macros (MacroExpander)
                  </h3>
                  <div className="grid gap-2.5 sm:grid-cols-2">
                    {active.macros.map((m) => (
                      <div
                        key={m.name}
                        className="rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] p-3"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <span className="font-mono text-[13px] font-semibold text-foreground">
                            {m.name}
                          </span>
                          <span className="rounded-[4px] bg-[var(--wb-amber-wash)] px-1.5 py-0.5 font-mono text-[10.5px] text-[var(--wb-amber)]">
                            macro
                          </span>
                        </div>
                        {m.description ? (
                          <p className="mt-1 text-[12px] leading-snug text-[var(--pg-dim)]">
                            {m.description}
                          </p>
                        ) : null}
                        <div className="mt-2 flex flex-wrap gap-1">
                          {m.parameters.map((p) => (
                            <span
                              key={p.name}
                              className="rounded-[4px] border border-[var(--pg-line)] px-1.5 py-0.5 font-mono text-[10.5px] text-muted-foreground"
                              title={`${p.kind}${p.required ? " (required)" : ""}`}
                            >
                              {p.name}
                              {p.required ? "*" : ""}
                            </span>
                          ))}
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              ) : null}

              <div className="space-y-2">
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <h3 className="text-[12.5px] font-medium text-[var(--pg-dim)]">
                    Registered components ({filteredComponents.length})
                  </h3>
                  <label className="relative flex w-56 max-w-full items-center">
                    <Search
                      className="pointer-events-none absolute left-2.5 size-3.5 text-[var(--pg-dim)]"
                      aria-hidden
                    />
                    <input
                      type="search"
                      value={query}
                      onChange={(e) => setQuery(e.target.value)}
                      placeholder="Filter components…"
                      aria-label="Filter components"
                      className={cn(
                        "h-8 w-full rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] pl-8 pr-2.5 text-[12.5px] text-foreground placeholder:text-[var(--pg-faint)]",
                        focusRing,
                      )}
                    />
                  </label>
                </div>
                <ul className="divide-y divide-[var(--pg-line)] rounded-[10px] border border-[var(--pg-line)] bg-[var(--pg-panel)]">
                  {filteredComponents.map((c) => {
                    const hasDoc =
                      isComponentName(c.name) ||
                      isCodeAnalyzerComponentName(c.name);
                    return (
                      <li
                        key={c.name}
                        className="flex items-baseline justify-between gap-3 px-3.5 py-2 text-[12.5px]"
                      >
                        <div className="min-w-0 flex-1">
                          <div className="flex items-center gap-2">
                            <span className="font-mono font-medium text-foreground">
                              {c.name}
                            </span>
                            {c.isMacro ? (
                              <span className="rounded-[4px] bg-[var(--wb-amber-wash)] px-1.5 py-0 font-mono text-[11px] text-[var(--wb-amber)]">
                                macro
                              </span>
                            ) : null}
                          </div>
                          {c.description ? (
                            <p className="mt-0.5 text-[12px] leading-snug text-[var(--pg-dim)]">
                              {c.description}
                            </p>
                          ) : null}
                        </div>
                        {hasDoc ? (
                          <Link
                            href={`/components/${c.name}`}
                            onClick={() => onOpenChange(false)}
                            className={cn(
                              "inline-flex flex-none items-center gap-0.5 rounded-[4px] px-1.5 py-0.5 text-[11.5px] text-[var(--wb-blue)] transition-colors hover:underline",
                              focusRing,
                            )}
                          >
                            <span>Docs</span>
                            <ArrowUpRight className="size-3" aria-hidden />
                          </Link>
                        ) : null}
                      </li>
                    );
                  })}
                  {filteredComponents.length === 0 ? (
                    <li className="px-3.5 py-4 text-center text-[12.5px] text-[var(--pg-dim)]">
                      No components match “{query}”.
                    </li>
                  ) : null}
                </ul>
              </div>
            </div>
          ) : active && snippetVariant ? (
            <div className="space-y-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="flex items-center gap-2">
                  <div
                    role="radiogroup"
                    aria-label="Prompt snippet format"
                    className="flex items-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] p-0.5"
                  >
                    {(
                      [
                        ["express", "Express"],
                        ["json", "DirectJson"],
                      ] as const
                    ).map(([id, label]) => (
                      <button
                        key={id}
                        type="button"
                        role="radio"
                        aria-checked={promptFormat === id}
                        onClick={() => setPromptFormat(id)}
                        className={cn(
                          "rounded-[4px] px-2.5 py-0.5 font-mono text-[11.5px] font-medium transition-colors",
                          promptFormat === id
                            ? "bg-[var(--pg-raised)] text-foreground"
                            : "text-muted-foreground hover:text-foreground",
                          focusRing,
                        )}
                      >
                        {label}
                      </button>
                    ))}
                  </div>
                  <span className="font-mono text-[12px] text-[var(--pg-dim)] tabular-nums">
                    {(
                      snippetVariant.charCount ??
                      snippetVariant.chars ??
                      snippetVariant.snippet.length
                    ).toLocaleString()}{" "}
                    chars
                  </span>
                </div>

                <button
                  type="button"
                  onClick={() => {
                    void copyText(snippetVariant.snippet).then((ok) => {
                      if (!ok) return;
                      setCopied(true);
                      setTimeout(() => setCopied(false), 1200);
                    });
                  }}
                  className={cn(
                    "inline-flex h-7 items-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 font-mono text-[11.5px] text-muted-foreground transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground",
                    focusRing,
                  )}
                >
                  {copied ? (
                    <Check className="size-3" />
                  ) : (
                    <Copy className="size-3" />
                  )}
                  {copied ? "Copied" : "Copy prompt"}
                </button>
              </div>

              <div className="rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-surface)] p-4">
                <pre className="whitespace-pre-wrap break-words font-mono text-[12px] leading-[1.6] text-foreground/90">
                  {snippetVariant.snippet}
                </pre>
              </div>
            </div>
          ) : null}
        </div>
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
}
