"use client";

import { useMemo, useState } from "react";
import type { ReactNode } from "react";
import { highlight } from "sugar-high";
import {
  AlertTriangle,
  ArrowRight,
  Box,
  Braces,
  CheckCircle2,
  ChevronDown,
  ChevronRight,
  Code2,
  FileCode2,
  FolderGit2,
  GitBranch,
  GitCompare,
  Info,
  Package,
  Search,
  XCircle,
} from "lucide-react";
import type { z } from "zod";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { cn } from "@/lib/utils";
import { chartRenderers } from "../catalog/renderers/charts";
import { contentRenderers } from "../catalog/renderers/content";
import { dataRenderers, TONE } from "../catalog/renderers/data";
import { feedbackRenderers } from "../catalog/renderers/feedback";
import { asArray } from "../catalog/renderers/format";
import { graphRenderers } from "../catalog/renderers/graphs";
import { inputRenderers } from "../catalog/renderers/inputs";
import { layoutRenderers } from "../catalog/renderers/layout";
import type {
  CodeAnalyzerComponentName,
  CodeAnalyzerDefinitions,
  CodeAnalyzerOwnComponentName,
} from "./definitions";

type Out<K extends keyof CodeAnalyzerDefinitions> = z.output<
  CodeAnalyzerDefinitions[K]["props"]
>;

type Props<K extends keyof CodeAnalyzerDefinitions> = Out<K> & {
  action?: () => void;
};

type CodeAnalyzerRenderer<K extends keyof CodeAnalyzerDefinitions> = (p: {
  props: Props<K>;
}) => ReactNode;

type CodeAnalyzerOwnRendererMap = {
  [K in CodeAnalyzerOwnComponentName]: CodeAnalyzerRenderer<K>;
};

function kindTone(kind: string) {
  const k = kind.toLowerCase();
  if (k.includes("interface")) return TONE.info;
  if (k.includes("record") || k.includes("struct")) return TONE.accent;
  if (k.includes("enum")) return TONE.warning;
  if (k.includes("method")) return TONE.positive;
  return TONE.default;
}

const SEV_META = {
  error: {
    icon: XCircle,
    badge: TONE.negative.soft,
    text: TONE.negative.text,
    label: "Error",
  },
  warning: {
    icon: AlertTriangle,
    badge: TONE.warning.soft,
    text: TONE.warning.text,
    label: "Warning",
  },
  info: {
    icon: Info,
    badge: TONE.info.soft,
    text: TONE.info.text,
    label: "Info",
  },
  hidden: {
    icon: CheckCircle2,
    badge: TONE.default.soft,
    text: "text-muted-foreground",
    label: "Hidden",
  },
} as const;

const EDGE_TONE = {
  direct: TONE.info.soft,
  transitive: TONE.default.soft,
  circular: TONE.negative.soft,
  nuget: TONE.accent.soft,
} as const;

const DIFF_META: Record<string, { badge: string; label: string }> = {
  breaking: { badge: TONE.negative.soft, label: "Breaking" },
  removed: { badge: TONE.negative.soft, label: "Removed" },
  changed: { badge: TONE.warning.soft, label: "Changed" },
  added: { badge: TONE.positive.soft, label: "Added" },
  unchanged: { badge: TONE.default.soft, label: "Unchanged" },
};

export const codeAnalyzerOwnRenderers: CodeAnalyzerOwnRendererMap = {
  SymbolCard: ({ props }) => {
    const kind = props.kind || "symbol";
    const modifiers = asArray<string>(props.modifiers);
    const metrics = asArray<{ label: string; value: string | number }>(
      props.metrics,
    );
    const sigHtml = useMemo(
      () => (props.signature ? highlight(props.signature) : ""),
      [props.signature],
    );
    const loc =
      props.file && props.line
        ? `${props.file}:${props.line}`
        : props.file || undefined;

    return (
      <div className="a2-card a2-enter flex w-full min-w-0 flex-col gap-3 p-4">
        <div className="flex min-w-0 flex-wrap items-start justify-between gap-2.5">
          <div className="flex min-w-0 items-start gap-2.5">
            <span
              className={cn(
                "grid size-8 flex-none place-items-center rounded-lg border",
                kindTone(kind).soft,
              )}
            >
              <Code2 className="size-4" />
            </span>
            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-2">
                <h3 className="truncate text-[14px] font-semibold tracking-tight text-foreground">
                  {props.name}
                </h3>
                <Badge
                  variant="outline"
                  className={cn("h-5 px-2 text-[10.5px]", kindTone(kind).soft)}
                >
                  {kind}
                </Badge>
                {props.visibility ? (
                  <Badge
                    variant="outline"
                    className="h-5 px-2 font-mono text-[10.5px]"
                  >
                    {props.visibility}
                  </Badge>
                ) : null}
              </div>
              {props.fullName ? (
                <p className="mt-0.5 truncate font-mono text-[11.5px] text-muted-foreground">
                  {props.fullName}
                </p>
              ) : null}
            </div>
          </div>

          {props.action && (props.actionLabel ?? "Inspect") ? (
            <Button
              size="sm"
              variant="secondary"
              onClick={() => props.action?.()}
            >
              {props.actionLabel ?? "Inspect"}
            </Button>
          ) : null}
        </div>

        {modifiers.length > 0 ? (
          <div className="flex flex-wrap gap-1.5">
            {modifiers.map((m, i) => (
              <Badge
                key={`${m}-${i}`}
                variant="outline"
                className="h-5 rounded-md font-mono text-[10.5px] text-muted-foreground"
              >
                {m}
              </Badge>
            ))}
          </div>
        ) : null}

        {props.signature ? (
          <pre className="a2-code overflow-x-auto rounded-lg border border-(--a2-line) bg-black/[0.025] px-3 py-2 font-mono text-[12px] leading-relaxed dark:bg-white/[0.03]">
            <code dangerouslySetInnerHTML={{ __html: sigHtml }} />
          </pre>
        ) : null}

        {props.summary ? (
          <p className="text-[12.5px] leading-relaxed text-foreground/85">
            {props.summary}
          </p>
        ) : null}

        {metrics.length > 0 ? (
          <div className="grid grid-cols-[repeat(auto-fit,minmax(110px,1fr))] gap-2 rounded-lg border border-(--a2-line) bg-black/[0.02] p-2.5 dark:bg-white/[0.02]">
            {metrics.map((m, i) => (
              <div key={`${m.label}-${i}`} className="min-w-0">
                <div className="truncate text-[10.5px] text-muted-foreground">
                  {m.label}
                </div>
                <div className="truncate text-[13px] font-semibold tabular-nums">
                  {String(m.value)}
                </div>
              </div>
            ))}
          </div>
        ) : null}

        {props.project || loc ? (
          <div className="flex flex-wrap items-center gap-x-4 gap-y-1 border-t border-(--a2-line) pt-2 text-[11.5px] text-muted-foreground">
            {props.project ? (
              <span className="inline-flex items-center gap-1.5">
                <FolderGit2 className="size-3.5" />
                {props.project}
              </span>
            ) : null}
            {loc ? (
              <span className="inline-flex items-center gap-1.5 font-mono">
                <FileCode2 className="size-3.5" />
                {loc}
              </span>
            ) : null}
          </div>
        ) : null}
      </div>
    );
  },

  DependencyGraph: ({ props }) => {
    const nodes = asArray<Props<"DependencyGraph">["nodes"][number]>(
      props.nodes,
    );
    const edges = asArray<Props<"DependencyGraph">["edges"][number]>(
      props.edges,
    );
    const cycles = asArray<string[]>(props.cycles);
    const [selected, setSelected] = useState<string | null>(props.root ?? null);

    const layers = useMemo(() => {
      const grouped = new Map<number, typeof nodes>();
      for (const n of nodes) {
        const layer = n.layer ?? 0;
        const list = grouped.get(layer) ?? [];
        list.push(n);
        grouped.set(layer, list);
      }
      return [...grouped.entries()].sort((a, b) => a[0] - b[0]);
    }, [nodes]);

    const visibleEdges = useMemo(
      () =>
        selected
          ? edges.filter((e) => e.from === selected || e.to === selected)
          : edges,
      [edges, selected],
    );

    return (
      <div className="a2-card a2-enter flex w-full min-w-0 flex-col gap-3 p-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex min-w-0 items-center gap-2">
            <Braces className="size-4 text-(--a2-accent)" />
            <h3 className="truncate text-[13.5px] font-semibold">
              {props.title ?? "Dependency graph"}
            </h3>
          </div>
          <div className="flex flex-wrap items-center gap-1.5">
            <Badge variant="outline" className="h-5 text-[11px] tabular-nums">
              {nodes.length} nodes
            </Badge>
            <Badge variant="outline" className="h-5 text-[11px] tabular-nums">
              {edges.length} edges
            </Badge>
            {selected ? (
              <Button
                size="xs"
                variant="ghost"
                onClick={() => setSelected(null)}
              >
                Show all edges
              </Button>
            ) : null}
          </div>
        </div>

        {cycles.length > 0 ? (
          <div className="rounded-lg border border-rose-400/25 bg-rose-400/[0.07] px-3 py-2 text-[12px] text-rose-800 dark:text-rose-200">
            <div className="font-semibold">
              {cycles.length} circular dependency{" "}
              {cycles.length === 1 ? "cycle" : "cycles"} detected
            </div>
            <ul className="mt-1 space-y-0.5 font-mono text-[11px]">
              {cycles.map((c, i) => (
                <li key={i}>{c.join(" -> ")}</li>
              ))}
            </ul>
          </div>
        ) : null}

        <div className="flex flex-col gap-2.5">
          {layers.map(([layer, items]) => (
            <div
              key={layer}
              className="rounded-lg border border-(--a2-line) bg-black/[0.015] p-2.5 dark:bg-white/[0.015]"
            >
              {layers.length > 1 ? (
                <div className="mb-1.5 text-[11.5px] font-medium text-muted-foreground">
                  Layer {layer}
                </div>
              ) : null}
              <div className="flex flex-wrap gap-1.5">
                {items.map((n) => {
                  const active = selected === n.id;
                  const related =
                    selected &&
                    edges.some(
                      (e) =>
                        (e.from === selected && e.to === n.id) ||
                        (e.to === selected && e.from === n.id),
                    );
                  return (
                    <button
                      key={n.id}
                      type="button"
                      onClick={() =>
                        setSelected((cur) => (cur === n.id ? null : n.id))
                      }
                      className={cn(
                        "inline-flex items-center gap-1.5 rounded-md border px-2.5 py-1 text-left text-[12px] transition",
                        active
                          ? "border-(--a2-accent) bg-[color-mix(in_oklch,var(--a2-accent)_14%,transparent)] font-semibold text-foreground"
                          : related
                            ? "border-sky-400/40 bg-sky-400/[0.08] text-foreground"
                            : "border-(--a2-line) bg-(--a2-surface) text-foreground/85 hover:border-(--a2-line-strong)",
                      )}
                    >
                      {n.kind === "nuget" ? (
                        <Package className="size-3 text-muted-foreground" />
                      ) : (
                        <Box className="size-3 text-muted-foreground" />
                      )}
                      <span>{n.label ?? n.id}</span>
                      {n.metrics ? (
                        <span className="text-[10.5px] text-muted-foreground">
                          {n.metrics}
                        </span>
                      ) : null}
                    </button>
                  );
                })}
              </div>
            </div>
          ))}
        </div>

        {visibleEdges.length > 0 ? (
          <div className="max-h-60 overflow-y-auto rounded-lg border border-(--a2-line) divide-y divide-(--a2-line)">
            {visibleEdges.map((e, i) => {
              const kind = e.kind ?? "direct";
              return (
                <div
                  key={`${e.from}-${e.to}-${i}`}
                  className="flex flex-wrap items-center justify-between gap-2 px-3 py-1.5 text-[12px]"
                >
                  <div className="flex min-w-0 items-center gap-1.5 font-mono text-[11.5px]">
                    <span className="truncate font-medium">{e.from}</span>
                    <ArrowRight className="size-3 flex-none text-muted-foreground" />
                    <span className="truncate">{e.to}</span>
                  </div>
                  <div className="flex items-center gap-1.5">
                    {e.label ? (
                      <span className="text-[11px] text-muted-foreground">
                        {e.label}
                      </span>
                    ) : null}
                    <Badge
                      variant="outline"
                      className={cn(
                        "h-4.5 px-1.5 text-[10px]",
                        EDGE_TONE[kind] ?? TONE.default.soft,
                      )}
                    >
                      {kind}
                    </Badge>
                  </div>
                </div>
              );
            })}
          </div>
        ) : null}
      </div>
    );
  },

  DiagnosticList: ({ props }) => {
    const items = asArray<Props<"DiagnosticList">["items"][number]>(
      props.items,
    );
    const [severityFilter, setSeverityFilter] = useState<string>("all");
    const [query, setQuery] = useState("");
    const [page, setPage] = useState(0);
    const pageSize = Math.max(1, props.pageSize ?? 12);

    const counts = useMemo(() => {
      const c = { error: 0, warning: 0, info: 0, hidden: 0 };
      for (const it of items) {
        if (it.severity in c) c[it.severity as keyof typeof c]++;
      }
      return c;
    }, [items]);

    const filtered = useMemo(() => {
      const q = query.trim().toLowerCase();
      return items.filter((it) => {
        if (severityFilter !== "all" && it.severity !== severityFilter)
          return false;
        if (!q) return true;
        return (
          it.message.toLowerCase().includes(q) ||
          (it.id ?? "").toLowerCase().includes(q) ||
          (it.file ?? "").toLowerCase().includes(q) ||
          (it.project ?? "").toLowerCase().includes(q)
        );
      });
    }, [items, severityFilter, query]);

    const pageCount = Math.max(1, Math.ceil(filtered.length / pageSize));
    const safePage = Math.min(page, pageCount - 1);
    const slice = filtered.slice(safePage * pageSize, (safePage + 1) * pageSize);

    return (
      <div className="a2-card a2-enter flex w-full min-w-0 flex-col overflow-hidden">
        <div className="flex flex-wrap items-center justify-between gap-2 border-b border-(--a2-line) px-4 py-3">
          <div className="flex items-center gap-2">
            <h3 className="text-[13.5px] font-semibold">
              {props.title ?? "Diagnostics"}
            </h3>
            <span className="text-[11px] text-muted-foreground tabular-nums">
              {filtered.length} of {items.length}
            </span>
          </div>
          <div className="flex flex-wrap items-center gap-1.5">
            {(["all", "error", "warning", "info"] as const).map((sev) => (
              <button
                key={sev}
                type="button"
                onClick={() => {
                  setSeverityFilter(sev);
                  setPage(0);
                }}
                className={cn(
                  "rounded-full border px-2.5 py-0.5 text-[11px] font-medium transition",
                  severityFilter === sev
                    ? "border-foreground/30 bg-foreground text-background"
                    : "border-(--a2-line) text-muted-foreground hover:text-foreground",
                )}
              >
                {sev === "all"
                  ? `All (${items.length})`
                  : `${SEV_META[sev].label} (${counts[sev]})`}
              </button>
            ))}
          </div>
        </div>

        {props.filterable !== false && items.length > 4 ? (
          <div className="border-b border-(--a2-line) px-4 py-2">
            <div className="relative max-w-xs">
              <Search className="pointer-events-none absolute top-1/2 left-2.5 size-3.5 -translate-y-1/2 text-muted-foreground" />
              <Input
                value={query}
                onChange={(e) => {
                  setQuery(e.target.value);
                  setPage(0);
                }}
                placeholder="Filter by code, file, or message"
                className="h-7.5 pl-8 text-[12px]"
              />
            </div>
          </div>
        ) : null}

        <div className="divide-y divide-(--a2-line)">
          {slice.map((d, i) => {
            const meta = SEV_META[d.severity] ?? SEV_META.info;
            const Icon = meta.icon;
            const loc =
              d.file && d.line ? `${d.file}:${d.line}` : d.file || undefined;
            return (
              <div
                key={`${d.id ?? "diag"}-${i}`}
                className="flex items-start gap-2.5 px-4 py-2.5"
              >
                <Icon className={cn("mt-0.5 size-4 flex-none", meta.text)} />
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-1.5">
                    {d.id ? (
                      <Badge
                        variant="outline"
                        className={cn(
                          "h-4.5 px-1.5 font-mono text-[10.5px]",
                          meta.badge,
                        )}
                      >
                        {d.id}
                      </Badge>
                    ) : null}
                    {d.project ? (
                      <span className="text-[11px] font-medium text-muted-foreground">
                        {d.project}
                      </span>
                    ) : null}
                    {loc ? (
                      <span className="font-mono text-[11px] text-muted-foreground">
                        {loc}
                      </span>
                    ) : null}
                  </div>
                  <p className="mt-1 text-[12.5px] leading-snug text-foreground/90">
                    {d.message}
                  </p>
                </div>
              </div>
            );
          })}
          {slice.length === 0 ? (
            <div className="px-4 py-6 text-center text-[12.5px] text-muted-foreground">
              No diagnostics match the active filter.
            </div>
          ) : null}
        </div>

        {pageCount > 1 ? (
          <div className="flex items-center justify-between border-t border-(--a2-line) px-4 py-2 text-[11px] text-muted-foreground">
            <span>
              Page {safePage + 1} of {pageCount}
            </span>
            <div className="flex gap-1">
              <Button
                size="xs"
                variant="ghost"
                disabled={safePage === 0}
                onClick={() => setPage((p) => Math.max(0, p - 1))}
              >
                Prev
              </Button>
              <Button
                size="xs"
                variant="ghost"
                disabled={safePage >= pageCount - 1}
                onClick={() => setPage((p) => Math.min(pageCount - 1, p + 1))}
              >
                Next
              </Button>
            </div>
          </div>
        ) : null}
      </div>
    );
  },

  HierarchyTree: ({ props }) => {
    const bases = asArray<NonNullable<Props<"HierarchyTree">["bases"]>[number]>(
      props.bases,
    );
    const interfaces = asArray<
      NonNullable<Props<"HierarchyTree">["interfaces"]>[number]
    >(props.interfaces);
    const derived = asArray<
      NonNullable<Props<"HierarchyTree">["derived"]>[number]
    >(props.derived);
    const [collapsed, setCollapsed] = useState<Record<string, boolean>>({});

    return (
      <div className="a2-card a2-enter flex w-full min-w-0 flex-col gap-3 p-4">
        <div className="flex items-center gap-2">
          <GitBranch className="size-4 text-(--a2-accent)" />
          <h3 className="text-[13.5px] font-semibold">
            {props.title ?? "Type hierarchy"}
          </h3>
        </div>

        {bases.length > 0 ? (
          <div className="flex flex-col gap-1">
            <span className="text-[11.5px] font-medium text-muted-foreground">
              Base types
            </span>
            <div className="flex flex-wrap items-center gap-1.5">
              {bases.map((b, i) => (
                <Badge
                  key={`${b.name}-${i}`}
                  variant="outline"
                  className="h-6 gap-1.5 px-2 font-mono text-[11.5px]"
                >
                  {b.kind ? (
                    <span className="text-muted-foreground">{b.kind}</span>
                  ) : null}
                  <span>{b.name}</span>
                </Badge>
              ))}
            </div>
          </div>
        ) : null}

        <div className="rounded-lg border border-(--a2-accent)/35 bg-[color-mix(in_oklch,var(--a2-accent)_10%,transparent)] px-3 py-2">
          <div className="font-mono text-[13px] font-semibold text-foreground">
            {props.symbol}
          </div>
          {interfaces.length > 0 ? (
            <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
              <span className="text-[11px] text-muted-foreground">
                Implements:
              </span>
              {interfaces.map((iface, i) => (
                <Badge
                  key={`${iface.name}-${i}`}
                  variant="outline"
                  className={cn("h-5 font-mono text-[10.5px]", TONE.info.soft)}
                >
                  {iface.name}
                </Badge>
              ))}
            </div>
          ) : null}
        </div>

        {derived.length > 0 ? (
          <div className="flex flex-col gap-1">
            <span className="text-[11.5px] font-medium text-muted-foreground">
              Derived &amp; implementations ({derived.length})
            </span>
            <ul className="space-y-1 border-l border-(--a2-line-strong) pl-3">
              {derived.map((d, i) => {
                const kids = asArray<{
                  name: string;
                  kind?: string;
                  project?: string;
                }>(d.children);
                const key = `${d.name}-${i}`;
                const isClosed = !!collapsed[key];
                return (
                  <li key={key} className="text-[12.5px]">
                    <div className="flex flex-wrap items-center gap-2 py-0.5">
                      {kids.length > 0 ? (
                        <button
                          type="button"
                          onClick={() =>
                            setCollapsed((cur) => ({
                              ...cur,
                              [key]: !cur[key],
                            }))
                          }
                          className="text-muted-foreground hover:text-foreground"
                          aria-label="Toggle children"
                        >
                          {isClosed ? (
                            <ChevronRight className="size-3.5" />
                          ) : (
                            <ChevronDown className="size-3.5" />
                          )}
                        </button>
                      ) : null}
                      <span className="font-mono font-medium text-foreground">
                        {d.name}
                      </span>
                      {d.kind ? (
                        <Badge
                          variant="outline"
                          className="h-4.5 px-1.5 text-[10px]"
                        >
                          {d.kind}
                        </Badge>
                      ) : null}
                      {d.project ? (
                        <span className="text-[11px] text-muted-foreground">
                          {d.project}
                        </span>
                      ) : null}
                    </div>
                    {kids.length > 0 && !isClosed ? (
                      <ul className="mt-1 ml-4 space-y-0.5 border-l border-(--a2-line) pl-3">
                        {kids.map((k, j) => (
                          <li
                            key={`${k.name}-${j}`}
                            className="flex items-center gap-2 py-0.5 font-mono text-[11.5px] text-muted-foreground"
                          >
                            <span>{k.name}</span>
                            {k.project ? (
                              <span className="font-sans text-[10.5px]">
                                ({k.project})
                              </span>
                            ) : null}
                          </li>
                        ))}
                      </ul>
                    ) : null}
                  </li>
                );
              })}
            </ul>
          </div>
        ) : null}
      </div>
    );
  },

  ApiDiffList: ({ props }) => {
    const items = asArray<Props<"ApiDiffList">["items"][number]>(props.items);

    return (
      <div className="a2-card a2-enter flex w-full min-w-0 flex-col overflow-hidden">
        <div className="flex flex-wrap items-center justify-between gap-2 border-b border-(--a2-line) px-4 py-3">
          <div className="flex min-w-0 items-center gap-2">
            <GitCompare className="size-4 text-(--a2-accent)" />
            <div className="min-w-0">
              <h3 className="truncate text-[13.5px] font-semibold">
                {props.title ?? "Public API surface"}
              </h3>
              {props.target ? (
                <p className="truncate font-mono text-[11px] text-muted-foreground">
                  {props.target}
                </p>
              ) : null}
            </div>
          </div>
          {props.action && (props.actionLabel ?? "") ? (
            <Button
              size="xs"
              variant="secondary"
              onClick={() => props.action?.()}
            >
              {props.actionLabel}
            </Button>
          ) : null}
        </div>

        <div className="divide-y divide-(--a2-line)">
          {items.map((it, i) => {
            const meta = DIFF_META[it.change] ?? DIFF_META.unchanged;
            return (
              <div
                key={`${it.symbol}-${i}`}
                className="flex flex-col gap-1 px-4 py-2.5"
              >
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex min-w-0 items-center gap-2">
                    <Badge
                      variant="outline"
                      className={cn("h-5 px-2 text-[10.5px]", meta.badge)}
                    >
                      {meta.label}
                    </Badge>
                    <span className="truncate font-mono text-[12.5px] font-medium">
                      {it.symbol}
                    </span>
                  </div>
                  <div className="flex items-center gap-1.5 text-[11px] text-muted-foreground">
                    {it.kind ? <span>{it.kind}</span> : null}
                    {it.project ? <span>({it.project})</span> : null}
                  </div>
                </div>
                {it.signature ? (
                  <code className="overflow-x-auto font-mono text-[11.5px] text-foreground/80">
                    {it.signature}
                  </code>
                ) : null}
                {it.detail ? (
                  <p className="text-[12px] text-muted-foreground">
                    {it.detail}
                  </p>
                ) : null}
              </div>
            );
          })}
          {items.length === 0 ? (
            <div className="px-4 py-6 text-center text-[12.5px] text-muted-foreground">
              No public API entries reported.
            </div>
          ) : null}
        </div>
      </div>
    );
  },
};

export const codeAnalyzerRenderers: {
  [K in CodeAnalyzerComponentName]: CodeAnalyzerRenderer<K>;
} = {
  ...(layoutRenderers as unknown as {
    [K in keyof typeof layoutRenderers]: CodeAnalyzerRenderer<K>;
  }),
  ...(contentRenderers as unknown as {
    [K in keyof typeof contentRenderers]: CodeAnalyzerRenderer<K>;
  }),
  ...(dataRenderers as unknown as {
    [K in keyof typeof dataRenderers]: CodeAnalyzerRenderer<K>;
  }),
  ...(chartRenderers as unknown as {
    [K in keyof typeof chartRenderers]: CodeAnalyzerRenderer<K>;
  }),
  ...(graphRenderers as unknown as {
    [K in keyof typeof graphRenderers]: CodeAnalyzerRenderer<K>;
  }),
  ...(inputRenderers as unknown as {
    [K in keyof typeof inputRenderers]: CodeAnalyzerRenderer<K>;
  }),
  ...(feedbackRenderers as unknown as {
    [K in keyof typeof feedbackRenderers]: CodeAnalyzerRenderer<K>;
  }),
  ...codeAnalyzerOwnRenderers,
};
