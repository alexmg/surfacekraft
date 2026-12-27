"use client";

import {
  forwardRef,
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import type { KeyboardEvent, Ref } from "react";
import { DropdownMenu } from "radix-ui";
import { ArrowLeft, BookOpen, Check, ChevronDown, PanelRightClose } from "lucide-react";
import { highlightExpress, highlightJson } from "@/components/app/json-view";
import { IntelligentUiCodeView } from "@/components/intelligent-ui/intelligent-ui-code-view";
import { McpAppInspectorView } from "@/components/mcp-apps/mcp-app-inspector";
import { DesignSystemLogo } from "@/components/site/design-system-logo";
import { useDesignSystem } from "@/design-systems/context";
import { DESIGN_SYSTEMS, designSystemLabel } from "@/design-systems/registry";
import type { DesignSystemId } from "@/design-systems/registry";
import { useRunStore } from "@/lib/run-store";
import { cn } from "@/lib/utils";
import { BuildPanel } from "./build-panel";
import { focusRing } from "./composer";
import { CSharpTab } from "./csharp-tab";
import { DataTab } from "./data-tab";
import { JsonTab } from "./json-tab";
import { activeId, kChars, useLink } from "./lines";
import type { LineViewMode, Shown, ShownLine } from "./lines";

export type WritesTab =
  | "lines"
  | "json"
  | "csharp"
  | "data"
  | "bridge"
  | "payloads"
  | "monitor";

const reducedMotion = () =>
  typeof matchMedia === "function" &&
  matchMedia("(prefers-reduced-motion: reduce)").matches;

/** Arrow keys, Home and End move through a tab list, choosing as they go (roving tabindex). */
function rovingKeyDown<T extends string>(
  e: KeyboardEvent<HTMLElement>,
  ids: readonly T[],
  current: T,
  select: (id: T) => void,
) {
  const i = ids.indexOf(current);
  const next =
    e.key === "ArrowRight" || e.key === "ArrowDown"
      ? ids[(i + 1) % ids.length]
      : e.key === "ArrowLeft" || e.key === "ArrowUp"
        ? ids[(i - 1 + ids.length) % ids.length]
        : e.key === "Home"
          ? ids[0]
          : e.key === "End"
            ? ids[ids.length - 1]
            : null;
  if (!next) return;
  e.preventDefault();
  select(next);
  e.currentTarget.parentElement
    ?.querySelector<HTMLElement>(`[data-roving="${next}"]`)
    ?.focus();
}

/** transitions.dev tabs sliding: the pill eases to the selected tab's box. */
function SlidingTabs({
  tabs,
  tab,
  onChange,
}: {
  tabs: Array<[WritesTab, string]>;
  tab: WritesTab;
  onChange: (t: WritesTab) => void;
}) {
  const bar = useRef<HTMLDivElement>(null);
  const [pill, setPill] = useState<{ x: number; w: number } | null>(null);
  const ids = tabs.map(([t]) => t);
  const labels = tabs.map(([, l]) => l).join("|");
  // Measured again whenever the tabs change size: the panel can mount hidden (collapsed, or the phone sheet
  // before it opens), where every tab measures 0, and the web font can land after the first measure.
  useLayoutEffect(() => {
    const root = bar.current;
    if (!root) return;
    const measure = () => {
      const el = root.querySelector<HTMLElement>(`[data-tab="${tab}"]`);
      setPill(
        el && el.offsetWidth ? { x: el.offsetLeft, w: el.offsetWidth } : null,
      );
    };
    measure();
    if (typeof ResizeObserver === "undefined") return;
    const ro = new ResizeObserver(measure);
    root
      .querySelectorAll<HTMLElement>("[data-tab]")
      .forEach((t) => ro.observe(t));
    return () => ro.disconnect();
  }, [tab, labels]);
  return (
    <div
      ref={bar}
      role="tablist"
      aria-label="What the model wrote"
      className="t-tabs wb-tabs flex-none"
    >
      <span
        className="t-tabs-pill"
        style={
          pill
            ? { width: pill.w, transform: `translateX(${pill.x}px)` }
            : { opacity: 0 }
        }
        aria-hidden
      />
      {tabs.map(([t, label]) => (
        <button
          key={t}
          id={`wb-tab-${t}`}
          data-tab={t}
          data-roving={t}
          role="tab"
          type="button"
          aria-selected={tab === t}
          aria-controls="wb-writes-panel"
          tabIndex={tab === t ? 0 : -1}
          onClick={() => onChange(t)}
          onKeyDown={(e) => rovingKeyDown(e, ids, tab, onChange)}
          className={cn("t-tab text-[12.5px] font-medium", focusRing)}
        >
          {label}
        </button>
      ))}
    </div>
  );
}

/**
 * "<Model> writes": the lines of the selected surface as the model writes them (Express, or JSON for a
 * JSON run), the whole surface as JSON with the editor, equivalent C# builder code, live dataModel/actions,
 * and monitor timings. Beside the conversation from 900px, where it collapses to a rail; on a phone it
 * opens over it, with a way back.
 *
 * Editing by hand (the JSON tab's editor, or "Start without AI") is a mode of its own: no model wrote
 * these lines, so the tabs for the model's lines and its monitor go, and Done goes back to them.
 */
export const WritesPane = forwardRef<HTMLButtonElement, WritesPaneProps>(
  function WritesPane(
    {
      title,
      linesLabel,
      shown,
      lineView,
      onLineView,
      tab,
      onTab,
      runId,
      jsonKey,
      jsonWide,
      onJsonWide,
      editing,
      soloHand = false,
      hasTurns = true,
      portal,
      onEditing,
      onDone,
      onBack,
      onCollapse,
      onOpenCatalog,
      collapseRef,
      className,
    },
    backRef,
  ) {
    const designSystem = useDesignSystem();
    const selectedWidget = useRunStore((s) =>
      s.selected ? s.widgets[s.selected] : undefined,
    );
    const selectedMcpApp = useRunStore((s) =>
      s.selected ? s.mcpApps[s.selected] : undefined,
    );
    const tabs: Array<[WritesTab, string]> = selectedMcpApp
      ? [
          ["lines", "App HTML"],
          [
            "bridge",
            selectedMcpApp.bridgeLog.length
              ? `Bridge (${selectedMcpApp.bridgeLog.length})`
              : "Bridge",
          ],
          ["payloads", "Payloads"],
          ["monitor", "Monitor"],
        ]
      : selectedWidget
        ? [
            ["lines", "Code"],
            ["monitor", "Monitor"],
          ]
        : [
            ["lines", linesLabel],
            ["json", "JSON"],
            ["csharp", "C#"],
            ["data", "Data"],
            ["monitor", "Monitor"],
          ];
    const activeTab: WritesTab = tabs.some(([id]) => id === tab)
      ? tab
      : "lines";
    const hand = !selectedMcpApp && !selectedWidget && activeTab === "json" && editing;
    const count =
      hand || selectedMcpApp || selectedWidget
        ? 0
        : shown.lines.filter((l) => l.kind === "line").length;
    const protocolLabel = selectedMcpApp
      ? `MCP App · ${selectedMcpApp.content.toolName}`
      : selectedWidget
        ? "Intelligent UI · sandbox"
        : hand || shown.format === "json"
          ? "A2UI JSON"
          : "A2UI Express";
    return (
      <section
        id="wb-writes-pane"
        aria-labelledby="wb-writes"
        data-wb-pane
        className={cn("wb-col flex min-h-0 flex-col", className)}
        onKeyDown={(e) => {
          // Phones: Escape goes back to the conversation (unless something inside used it, like unpinning a line).
          if (
            e.key === "Escape" &&
            !e.defaultPrevented &&
            matchMedia("(max-width: 899px)").matches
          )
            onBack();
        }}
      >
        <div
          className={cn(
            "flex h-[52px] max-[899px]:h-[60px] flex-none items-center justify-between gap-2 border-b border-[var(--pg-line)] px-5 max-[899px]:pl-2 max-[899px]:pr-4 min-[900px]:pr-2.5",
            soloHand && "min-[900px]:pl-3",
          )}
          data-wb-pane-head
        >
          <div className="flex min-w-0 items-center gap-1">
            <button
              ref={backRef}
              type="button"
              onClick={onBack}
              data-code-back
              className={cn(
                "inline-flex h-8 max-[899px]:h-11 flex-none items-center gap-1.5 rounded-[6px] px-2 text-[13.5px] font-medium text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground",
                !soloHand && "min-[900px]:hidden",
                focusRing,
              )}
            >
              <ArrowLeft className="size-4" aria-hidden />
              Chat
            </button>
            <span
              aria-hidden
              className={cn(
                "mr-2 h-5 w-px flex-none bg-[var(--pg-line)]",
                !soloHand && "min-[900px]:hidden",
              )}
            />
            <h2
              id="wb-writes"
              className="truncate font-display text-[14.5px] font-semibold tracking-[-0.01em] text-foreground"
            >
              {title}
            </h2>
          </div>
          <div className="flex min-w-0 flex-none items-center gap-1.5">
            <span
              className="min-w-0 flex-none truncate font-mono text-[12px] text-[var(--pg-dim)] tabular-nums"
              data-lines-label
            >
              <span
                className={cn(
                  count > 0 ? "max-[1279px]:hidden" : "max-[639px]:hidden",
                )}
              >
                {protocolLabel}
              </span>
              {count ? <span className="max-[1279px]:hidden"> · </span> : null}
              {count ? `${count} ${count === 1 ? "line" : "lines"}` : ""}
            </span>
            {hand ? (
              <DropdownMenu.Root>
                <DropdownMenu.Trigger
                  aria-label={`Design system: ${designSystemLabel(designSystem.id)}`}
                  title="Switch preview design system"
                  data-hand-design-system
                  className={cn(
                    "ml-1 inline-flex h-8 max-[899px]:h-11 flex-none items-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 max-[899px]:px-2 text-[12.5px] font-medium text-foreground transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--pg-raised)]",
                    focusRing,
                  )}
                >
                  <DesignSystemLogo id={designSystem.id} className="size-3.5" />
                  <span className="min-[480px]:hidden">
                    {designSystem.id === "surfacekraft"
                      ? "Style"
                      : designSystem.id === "material"
                        ? "M3"
                        : designSystem.id === "byoc"
                          ? "BYOC"
                          : "shadcn"}
                  </span>
                  <span className="max-[479px]:hidden">
                    {designSystemLabel(designSystem.id)}
                  </span>
                  <ChevronDown className="size-3.5 opacity-60" aria-hidden />
                </DropdownMenu.Trigger>
                <DropdownMenu.Portal container={portal}>
                  <DropdownMenu.Content
                    side="bottom"
                    align="end"
                    sideOffset={6}
                    className="z-50 w-[18.5rem] rounded-[10px] border border-[var(--pg-line)] bg-[var(--pg-panel)] p-1.5 text-foreground shadow-[0_12px_32px_-8px_var(--pg-shadow)]"
                  >
                    <DropdownMenu.Label className="px-2 pb-1 pt-1.5 text-[12px] font-medium text-[var(--pg-dim)]">
                      Preview design system
                    </DropdownMenu.Label>
                    <DropdownMenu.RadioGroup
                      value={designSystem.id}
                      onValueChange={(v) =>
                        designSystem.setId(v as DesignSystemId)
                      }
                    >
                      {DESIGN_SYSTEMS.map((d) => (
                        <DropdownMenu.RadioItem
                          key={d.id}
                          value={d.id}
                          data-design-system={d.id}
                          className="relative flex cursor-pointer select-none items-start gap-2.5 rounded-[6px] px-2.5 py-2 text-left text-[13px] text-foreground outline-none data-[highlighted]:bg-[var(--pg-raised)] data-[state=checked]:bg-[var(--wb-blue-wash)]"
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
                              <span className="text-[11.5px] text-[var(--pg-faint)]">
                                {d.note}
                              </span>
                            </span>
                            <span className="mt-0.5 block text-[12px] leading-snug text-[var(--pg-dim)]">
                              {d.hint}
                            </span>
                          </span>
                          <span className="mt-0.5 flex size-4 flex-none items-center justify-center">
                            <DropdownMenu.ItemIndicator>
                              <Check
                                className="size-3.5 text-[var(--wb-blue)]"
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
            ) : null}
            {hand && hasTurns && !soloHand ? (
              <button
                type="button"
                onClick={onDone}
                aria-label="Done editing"
                data-hand-done
                className={cn(
                  "ml-1 inline-flex h-8 max-[899px]:h-11 flex-none items-center rounded-[6px] border border-[var(--pg-line)] px-3 text-[13px] font-medium text-foreground transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--pg-raised)]",
                  focusRing,
                )}
              >
                Done
              </button>
            ) : null}
            {onOpenCatalog ? (
              <button
                type="button"
                onClick={onOpenCatalog}
                aria-label="Inspect catalog & prompt"
                title="Inspect catalog & prompt"
                data-open-catalog
                className={cn(
                  "inline-flex size-8 max-[899px]:size-11 flex-none items-center justify-center rounded-[6px] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground",
                  focusRing,
                )}
              >
                <BookOpen className="size-4" aria-hidden />
              </button>
            ) : null}
            {/* Beside the conversation only: folds the panel to the rail at the window's edge. */}
            {soloHand ? null : (
              <button
                ref={collapseRef}
                type="button"
                onClick={onCollapse}
                aria-expanded
                aria-controls="wb-writes-pane"
                aria-label="Collapse panel"
                title="Collapse panel"
                data-wb-collapse
                className={cn(
                  "hidden size-8 flex-none items-center justify-center rounded-[6px] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground min-[900px]:inline-flex",
                  focusRing,
                )}
              >
                <PanelRightClose className="size-4" aria-hidden />
              </button>
            )}
          </div>
        </div>
        {hand ? null : (
          <div
            className="flex-none border-b border-[var(--pg-line)] px-4 py-2"
            data-wb-pane-tabs
          >
            <SlidingTabs tabs={tabs} tab={activeTab} onChange={onTab} />
          </div>
        )}
        <div
          id="wb-writes-panel"
          role={hand ? undefined : "tabpanel"}
          aria-labelledby={hand ? undefined : `wb-tab-${activeTab}`}
          className="flex min-h-0 flex-1 flex-col"
        >
          {activeTab === "lines" ? (
            selectedMcpApp ? (
              <McpAppInspectorView app={selectedMcpApp} view="html" />
            ) : selectedWidget ? (
              <IntelligentUiCodeView widget={selectedWidget} />
            ) : (
              <LinesView
                shown={shown}
                lineView={lineView}
                onLineView={onLineView}
              />
            )
          ) : activeTab === "bridge" && selectedMcpApp ? (
            <McpAppInspectorView app={selectedMcpApp} view="bridge" />
          ) : activeTab === "payloads" && selectedMcpApp ? (
            <McpAppInspectorView app={selectedMcpApp} view="payloads" />
          ) : activeTab === "json" ? (
            <JsonTab
              key={jsonKey}
              wide={jsonWide}
              onWide={onJsonWide}
              canToggleWide={!soloHand}
              editing={editing}
              onEditing={onEditing}
              jsonOnly
            />
          ) : activeTab === "csharp" ? (
            <CSharpTab />
          ) : activeTab === "data" ? (
            <DataTab />
          ) : (
            <BuildPanel runId={runId} />
          )}
        </div>
      </section>
    );
  },
);

type WritesPaneProps = {
  title: string;
  linesLabel: string;
  shown: Shown;
  lineView: LineViewMode;
  onLineView: (v: LineViewMode) => void;
  tab: WritesTab;
  onTab: (t: WritesTab) => void;
  runId: string | null | undefined;
  jsonKey: number;
  jsonWide: boolean;
  onJsonWide: (wide: boolean) => void;
  /** The JSON tab's editor is open: with the JSON tab, the panel is in its editing-by-hand mode. */
  editing: boolean;
  /** Desktop "start without AI" before any chat turn: full-bleed editor + preview with no empty chat column. */
  soloHand?: boolean;
  /** Whether the conversation already has at least one turn (controls Done vs single <- Chat exit). */
  hasTurns?: boolean;
  /** Portal container for header dropdowns so `.pg-root` CSS tokens apply. */
  portal?: HTMLElement | null;
  onEditing: (on: boolean) => void;
  /** Leaves editing by hand. */
  onDone: () => void;
  /** Phones: back to the conversation. */
  onBack: () => void;
  /** 900px and up: fold the panel away, leaving the conversation the full width. */
  onCollapse: () => void;
  /** Opens the Catalog & Prompt Inspector drawer. */
  onOpenCatalog?: () => void;
  collapseRef?: Ref<HTMLButtonElement>;
  className?: string;
};

function LinesView({
  shown,
  lineView,
  onLineView,
}: {
  shown: Shown;
  lineView: LineViewMode;
  onLineView: (v: LineViewMode) => void;
}) {
  const link = useLink();
  const active = activeId(link);
  const scroller = useRef<HTMLDivElement>(null);
  const stick = useRef(true);
  const lines = shown.lines;
  const ids = useMemo(
    () => lines.filter((l) => l.id).map((l) => l.key),
    [lines],
  );
  const [focusKey, setFocusKey] = useState<string | null>(null);
  const tabbable = focusKey && ids.includes(focusKey) ? focusKey : ids[0];
  const count = lines.filter((l) => l.kind === "line").length;

  const macroSummary = useMemo(() => {
    if (!shown.macros.length) return [];
    const byName = new Map<string, { count: number; components: number }>();
    for (const m of shown.macros) {
      const prev = byName.get(m.macro) ?? { count: 0, components: 0 };
      byName.set(m.macro, {
        count: prev.count + 1,
        components: prev.components + m.components,
      });
    }
    return [...byName.entries()].map(([macro, stats]) => ({
      macro,
      ...stats,
    }));
  }, [shown.macros]);

  // Follow the newest line while the model writes, unless the visitor scrolled up to read.
  useLayoutEffect(() => {
    const el = scroller.current;
    if (el && stick.current && shown.writing) el.scrollTop = el.scrollHeight;
  }, [lines.length, shown.writing]);

  // A component hovered in the conversation brings its line into view.
  useEffect(() => {
    if (link.hover?.from !== "surface" || !active) return;
    const el = scroller.current;
    const line = el?.querySelector<HTMLElement>(
      `[data-line-id="${CSS.escape(active)}"]`,
    );
    if (!el || !line) return;
    const top = line.offsetTop;
    if (
      top < el.scrollTop + 8 ||
      top + line.offsetHeight > el.scrollTop + el.clientHeight - 8
    ) {
      el.scrollTo({
        top: Math.max(0, top - el.clientHeight / 3),
        behavior: reducedMotion() ? "auto" : "smooth",
      });
    }
  }, [active, link.hover?.from]);

  const move = (e: KeyboardEvent<HTMLButtonElement>, key: string) => {
    const i = ids.indexOf(key);
    const next =
      e.key === "ArrowDown"
        ? ids[Math.min(ids.length - 1, i + 1)]
        : e.key === "ArrowUp"
          ? ids[Math.max(0, i - 1)]
          : e.key === "Home"
            ? ids[0]
            : e.key === "End"
              ? ids[ids.length - 1]
              : null;
    if (e.key === "Escape" && link.pinned) {
      e.preventDefault();
      link.togglePin(link.pinned);
      return;
    }
    if (!next) return;
    e.preventDefault();
    setFocusKey(next);
    scroller.current
      ?.querySelector<HTMLElement>(`[data-line-key="${next}"]`)
      ?.focus();
  };

  return (
    <div className="flex min-h-0 flex-1 flex-col">
      {shown.hasMacros && !shown.writing ? (
        <div
          className="flex flex-none flex-wrap items-center justify-between gap-2 border-b border-[var(--pg-line)] bg-[var(--pg-surface)] px-5 py-2 max-[899px]:px-4"
          data-macro-bar
        >
          <div className="flex flex-wrap items-center gap-1.5 font-mono text-[11px]">
            {macroSummary.length ? (
              macroSummary.map((m) => (
                <span
                  key={m.macro}
                  className="inline-flex items-center gap-1 rounded border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-1.5 py-0.5 text-[var(--wb-amber)]"
                  title="Server-expanded macro component (MacroExpander)"
                >
                  <span>
                    {m.macro} ×{m.count}
                  </span>
                  <span className="text-[var(--pg-dim)]">
                    → {m.components} primitives
                  </span>
                </span>
              ))
            ) : (
              <span className="inline-flex items-center rounded border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-1.5 py-0.5 text-[var(--wb-amber)]">
                Server macro expanded
              </span>
            )}
          </div>
      <div
        role="radiogroup"
        aria-label="Macro view"
        className="flex flex-none items-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] p-0.5"
      >
        {(
          [
            ["authored", "Authored"],
            ["expanded", "Expanded"],
          ] as const
        ).map(([id, label]) => (
          <button
            key={id}
            type="button"
            role="radio"
            aria-checked={lineView === id}
            onClick={() => onLineView(id)}
            data-macro-view={id}
            className={cn(
              "rounded-[4px] px-2.5 py-0.5 font-mono text-[11px] font-medium transition-colors",
              lineView === id
                ? "bg-[var(--pg-raised)] text-foreground"
                : "text-muted-foreground hover:text-foreground",
              focusRing,
            )}
          >
            {label}
          </button>
        ))}
      </div>
    </div>
  ) : null}
  {shown.note ? (
    <p
      className="flex-none border-b border-[var(--pg-line)] px-5 py-2.5 text-[12.5px] leading-snug text-[var(--pg-dim)] max-[899px]:px-4"
      data-lines-note
    >
      {shown.note}
    </p>
  ) : null}
  <div
    ref={scroller}
    onScroll={(e) => {
      const el = e.currentTarget;
      stick.current = el.scrollHeight - el.scrollTop - el.clientHeight < 48;
    }}
    className="wb-scroll relative min-h-0 flex-1 overflow-y-auto bg-[var(--pg-surface)] py-3"
  >
    {lines.length ? (
      <ol
        aria-label="Lines the model wrote"
        className="wb-lines font-mono text-[13px] leading-[1.75]"
      >
        {lines.map((l) =>
          l.kind === "divider" ? (
            <li key={l.key} className="wb-divider">
              <span>{l.text}</span>
            </li>
          ) : (
            <Line
              key={l.key}
              line={l}
              active={!!l.id && l.id === active}
              pinned={!!l.id && l.id === link.pinned}
              tabbable={l.key === tabbable}
              onKeyDown={move}
              onFocusKey={setFocusKey}
            />
          ),
        )}
        {shown.writing ? (
          <li aria-hidden className="wb-line wb-line-plain">
            <span className="wb-ln">{count + 1}</span>
            <span className="wb-code">
              <span className="wb-caret" />
            </span>
          </li>
        ) : null}
      </ol>
    ) : shown.status ? (
      <div className="px-5 max-[899px]:px-4" role="status">
        <p className="flex items-center gap-2.5 font-mono text-[13px] text-[var(--pg-dim)]">
          {shown.writing ? <span className="wb-caret" aria-hidden /> : null}
          <span>{shown.status}</span>
        </p>
      </div>
    ) : (
      <p className="px-5 text-[13.5px] leading-relaxed text-[var(--pg-dim)] max-[899px]:px-4">
        The model&apos;s lines show here as it writes them, one per
        component.
      </p>
    )}
  </div>
  {count ? (
    <div
      className="flex flex-none flex-wrap items-center justify-between gap-x-4 gap-y-1 border-t border-[var(--pg-line)] px-5 py-3 font-mono text-[12.5px] text-[var(--pg-dim)] tabular-nums max-[899px]:px-4"
      data-lines-footer
    >
      <span>{`${kChars(shown.chars)} characters${shown.writing ? " so far" : ""}`}</span>
      {shown.compare ? (
        <span>
          {shown.compare.label}: {kChars(shown.compare.chars)}
        </span>
      ) : null}
    </div>
  ) : null}
</div>
  );
}

function Line({
  line,
  active,
  pinned,
  tabbable,
  onKeyDown,
  onFocusKey,
}: {
  line: ShownLine;
  active: boolean;
  pinned: boolean;
  tabbable: boolean;
  onKeyDown: (e: KeyboardEvent<HTMLButtonElement>, key: string) => void;
  onFocusKey: (key: string) => void;
}) {
  const link = useLink();
  const html = useMemo(
    () =>
      line.format === "json"
        ? highlightJson(spacedJson(line.text))
        : highlightExpress(line.text),
    [line.text, line.format],
  );
  const body = (
    <>
      <span className="wb-ln">{line.n}</span>
      <span className="min-w-0">
        {line.isMacro ? (
          <span className="mb-0.5 inline-block rounded border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-1 font-sans text-[11px] font-medium leading-[1.35] text-[var(--wb-amber)]">
            macro{line.macroName ? ` · ${line.macroName}` : ""}
          </span>
        ) : line.macroName ? (
          <span className="mb-0.5 inline-block rounded border border-[var(--pg-line)] px-1 font-sans text-[11px] leading-[1.35] text-[var(--pg-dim)]">
            from {line.macroName}
          </span>
        ) : null}
        <code
          className={cn(
            "wb-code pg-json block",
            line.format === "json" && "wb-code-json",
          )}
          dangerouslySetInnerHTML={{ __html: html }}
        />
      </span>
    </>
  );
  if (!line.id) return <li className="wb-line wb-line-plain">{body}</li>;
  const id = line.id;
  return (
    <li
      className="wb-line"
      data-active={active || undefined}
      data-pinned={pinned || undefined}
    >
      <button
        type="button"
        className="wb-line-btn"
        data-line-id={id}
        data-line-key={line.key}
        tabIndex={tabbable ? 0 : -1}
        aria-pressed={pinned}
        aria-label={`Line ${line.n}, ${id}${pinned ? ", pinned" : ""}`}
        // Pointer events, like the conversation's: mouse events would arrive after its pointerover and undo it.
        onPointerEnter={() => link.setHover({ id, from: "line" })}
        onPointerLeave={() => link.setHover(null)}
        onFocus={() => {
          onFocusKey(line.key);
          link.setHover({ id, from: "line" });
        }}
        onBlur={() => link.setHover(null)}
        onClick={() => link.togglePin(id)}
        onKeyDown={(e) => onKeyDown(e, line.key)}
      >
        {body}
      </button>
    </li>
  );
}

/** A component as compact JSON, with a space after each colon and comma so it wraps between values, not inside them. */
function spacedJson(text: string) {
  try {
    return JSON.stringify(JSON.parse(text), null, 1)
      .replace(/([[{])\n\s*/g, "$1")
      .replace(/\n\s*([\]}])/g, "$1")
      .replace(/\n\s*/g, " ");
  } catch {
    return text;
  }
}
