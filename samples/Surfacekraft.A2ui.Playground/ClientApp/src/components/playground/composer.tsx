"use client";

import {
  useEffect,
  useId,
  useLayoutEffect,
  useRef,
  useState,
  useSyncExternalStore,
} from "react";
import type {
  KeyboardEvent,
  MutableRefObject,
  ReactNode,
  SubmitEvent,
} from "react";
import Link from "next/link";
import { DropdownMenu } from "radix-ui";
import { useAgent, useAguiClient } from "@/lib/agui-client";
import {
  ArrowUp,
  BookOpen,
  Boxes,
  Check,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  CodeXml,
  Cpu,
  Lightbulb,
  ShieldAlert,
  Square,
  Wrench,
} from "lucide-react";
import { forgetChat } from "@/components/app/agent-tap";
import { CATALOG_CHOICES, useMode } from "@/components/app/providers";
import type { CatalogChoiceId } from "@/components/app/providers";
import { useSend } from "@/components/app/use-send";
import { DesignSystemLogo } from "@/components/site/design-system-logo";
import { useDesignSystem } from "@/design-systems/context";
import { DESIGN_SYSTEMS, designSystemLabel } from "@/design-systems/registry";
import type { DesignSystemId } from "@/design-systems/registry";
import {
  groupedExtraPromptsForRail,
  groupedPromptsForRail,
  startersForRail,
  suggestionsForRail,
} from "@/lib/example-prompts";
import type { PromptTag } from "@/lib/example-prompts";
import type { McpRegistrySnapshot } from "@/lib/mcp-api";
import {
  FORMAT_OPTIONS,
  VALIDATION_MODE_OPTIONS,
  modelLabel,
} from "@/lib/model-options";
import type { Format, ModelId, ValidationMode } from "@/lib/model-options";
import { runStore } from "@/lib/run-store";
import { cn } from "@/lib/utils";
import { useSwitchCatalog } from "./catalog-switcher";

function resolveModelLogo(id: string): { file: string; color: boolean } | null {
  const lower = id.toLowerCase();
  if (lower.includes("gemini")) return { file: "gemini-color", color: true };
  if (lower.includes("gemma")) return { file: "gemma-color", color: true };
  if (/^(gpt|o[134]|chatgpt|openai)|openai/.test(lower))
    return { file: "openai", color: false };
  return null;
}

function ModelLogo({ id, small }: { id: ModelId; small?: boolean }) {
  const logo = id ? resolveModelLogo(id) : null;
  if (!logo) {
    return (
      <Cpu
        aria-hidden
        className={small ? "size-[13px] flex-none" : "mt-[2px] size-4 flex-none"}
      />
    );
  }
  if (logo.color)
    return (
      // eslint-disable-next-line @next/next/no-img-element
      <img
        src={`/brand/models/${logo.file}.svg`}
        alt=""
        aria-hidden
        className={small ? "size-[13px] flex-none" : "size-4 flex-none"}
      />
    );
  return (
    <span
      aria-hidden
      className={`${small ? "size-[13px]" : "size-4"} flex-none bg-current [mask-position:center] [mask-repeat:no-repeat] [mask-size:contain]`}
      style={{ maskImage: `url(/brand/models/${logo.file}.svg)` }}
    />
  );
}

export const focusRing =
  "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--wb-violet-ring)]";

/**
 * A short window or a small square viewport (for example, a landscape phone): the chrome around the
 * answer shrinks. The same query is in compact.css, which does the shrinking; this is for what CSS cannot change.
 */
const COMPACT =
  "(max-height: 700px), (max-width: 899px) and (max-height: 860px) and (min-aspect-ratio: 3/4)";
function mediaStore(query: string) {
  return {
    subscribe: (fn: () => void) => {
      const mq = matchMedia(query);
      mq.addEventListener("change", fn);
      return () => mq.removeEventListener("change", fn);
    },
    matches: () => matchMedia(query).matches,
  };
}
const compactStore = mediaStore(COMPACT);
const useCompact = () =>
  useSyncExternalStore(
    compactStore.subscribe,
    compactStore.matches,
    () => false,
  );
/** A phone held upright, where the long placeholder would wrap to a second line. */
const narrowStore = mediaStore("(max-width: 639px)");
const useNarrow = () =>
  useSyncExternalStore(narrowStore.subscribe, narrowStore.matches, () => false);

/**
 * Keeps a wrapping list to its first two rows: items that would start a third are hidden (and so leave the
 * tab order), measured again whenever the list changes width.
 */
function useTwoRows(ref: React.RefObject<HTMLElement | null>, on: boolean) {
  useLayoutEffect(() => {
    const list = ref.current;
    if (!on || !list) return;
    const fit = () => {
      const items = Array.from(list.children) as HTMLElement[];
      items.forEach((li) => (li.hidden = false));
      // Compact: one row that scrolls sideways (compact.css), so every prompt stays.
      if (getComputedStyle(list).flexWrap === "nowrap") return;
      const rows = [...new Set(items.map((li) => li.offsetTop))].sort(
        (a, b) => a - b,
      );
      const last = rows[Math.min(1, rows.length - 1)];
      items.forEach((li) => (li.hidden = li.offsetTop > last));
    };
    fit();
    // The web font can land after the first fit and change every item's width.
    let live = true;
    void document.fonts?.ready.then(() => live && fit());
    let width = list.clientWidth;
    const ro = new ResizeObserver(() => {
      if (list.clientWidth === width) return;
      width = list.clientWidth;
      fit();
    });
    ro.observe(list);
    // The list switches between two wrapping rows and one scrolling row without changing width.
    const mq = matchMedia(COMPACT);
    mq.addEventListener("change", fit);
    return () => {
      live = false;
      ro.disconnect();
      mq.removeEventListener("change", fit);
    };
  }, [ref, on]);
}

const menu =
  "z-50 min-w-[16rem] max-w-[calc(100vw-2rem)] rounded-[10px] border outline-none border-[var(--pg-line-strong)] bg-popover p-1 text-popover-foreground shadow-[0_12px_32px_-12px_var(--pg-shadow)] data-[state=open]:animate-in data-[state=open]:fade-in-0 data-[state=open]:zoom-in-95 data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[side=top]:slide-in-from-bottom-1 data-[side=right]:slide-in-from-left-1";
const menuItem =
  "flex cursor-default items-center gap-2.5 rounded-[6px] px-2.5 py-2 text-[13.5px] leading-snug outline-none select-none data-[highlighted]:bg-[var(--pg-raised)] data-[state=open]:bg-[var(--pg-raised)] data-[disabled]:pointer-events-none data-[disabled]:opacity-50 [&>svg]:size-4 [&>svg]:flex-none [&>svg]:text-[var(--pg-dim)]";

const rule = "mx-1 my-1 h-px bg-[var(--pg-line)]";
/** A ghost button on the prompt box's second row that opens a menu (Design, the model): its logo brightens when hovered or open. */
const pickerTriggerBase =
  "group/pick h-8 max-[899px]:h-11 max-[459px]:px-1.5 max-[459px]:gap-1 max-[459px]:text-[12px] items-center gap-1.5 rounded-[6px] px-2 text-[13px] font-medium text-[var(--pg-dim)] transition-[background-color,color] hover:bg-[var(--pg-raised)] hover:text-foreground data-[state=open]:bg-[var(--pg-raised)] data-[state=open]:text-foreground [&_.pick-logo]:opacity-80 [&_.pick-logo]:saturate-[.7] [&_.pick-logo]:transition-[filter,opacity] hover:[&_.pick-logo]:opacity-100 hover:[&_.pick-logo]:saturate-100 data-[state=open]:[&_.pick-logo]:opacity-100 data-[state=open]:[&_.pick-logo]:saturate-100";

const SHORT_DESIGN_SYSTEM_LABEL: Record<DesignSystemId, string> = {
  surfacekraft: "Style",
  shadcn: "shadcn",
  material: "M3",
  byoc: "BYOC",
};

/** Ensures the landing arrival stagger plays once on initial load, not on every rail or catalog click. */
let landingRisePlayed = false;

const SANDBOX_THEME_HINTS: Record<DesignSystemId, string> = {
  surfacekraft: "Surfacekraft obsidian & alabaster token palette.",
  shadcn: "Neutral shadcn/ui color, border, and radius tokens.",
  material: "Material 3 Expressive surface and accent tokens.",
  byoc: "Custom enterprise token palette for host-themed widgets.",
};

function compactModelLabel(label: string): string {
  return label
    .replace(
      /^(OpenAI|Azure|Anthropic|Google|Ollama|OpenRouter)\s+/i,
      "",
    )
    .replace(/\s*\((Responses|Chat|Completions)\)\s*$/i, "")
    .trim();
}
const pickerTrigger = cn(pickerTriggerBase, "inline-flex flex-none");

/** The sub-lists the Compiler menu opens. */
type List =
  | "catalog"
  | "design-system"
  | "model"
  | "format"
  | "validation"
  | "prompts";
const LIST_TITLE: Record<List, string> = {
  catalog: "Catalog",
  "design-system": "Design system",
  model: "Model",
  format: "Format",
  validation: "Validation",
  prompts: "Try a prompt",
};

/**
 * An entry in the Design menu that opens a list: what it sets, the current choice on the right, and the list in a
 * submenu beside the menu. On a phone, where a submenu would run off the screen, the list takes the menu's place.
 */
function Opens({
  list,
  icon,
  value,
  inPlace,
  onOpen,
  portal,
  subContentClassName,
  children,
}: {
  list: List;
  icon: ReactNode;
  value?: ReactNode;
  inPlace: boolean;
  onOpen: (list: List) => void;
  portal: HTMLElement | null;
  subContentClassName?: string;
  children: ReactNode;
}) {
  const row = (
    <>
      {icon}
      {LIST_TITLE[list]}
      {value ? (
        <span className="ml-auto flex items-center gap-1.5 pl-4 text-[12.5px] text-[var(--pg-dim)]">
          {value}
        </span>
      ) : null}
      <ChevronRight className={value ? "-ml-1" : "ml-auto"} aria-hidden />
    </>
  );
  if (inPlace)
    return (
      <DropdownMenu.Item
        data-opens={list}
        onSelect={(e) => {
          e.preventDefault();
          onOpen(list);
        }}
        className={menuItem}
      >
        {row}
      </DropdownMenu.Item>
    );
  return (
    <DropdownMenu.Sub>
      <DropdownMenu.SubTrigger data-opens={list} className={menuItem}>
        {row}
      </DropdownMenu.SubTrigger>
      <DropdownMenu.Portal container={portal}>
        <DropdownMenu.SubContent
          sideOffset={6}
          className={cn(menu, "w-[19rem]", subContentClassName)}
        >
          {children}
        </DropdownMenu.SubContent>
      </DropdownMenu.Portal>
    </DropdownMenu.Sub>
  );
}

/** A choice in a picker's submenu: its name and note, a line on what it does, and a check when it is the current one. */
function Choice({
  label,
  note,
  hint,
}: {
  label: string;
  note?: string;
  hint?: string;
}) {
  return (
    <>
      <span className="flex min-w-0 flex-1 flex-col gap-0.5">
        <span>
          {label}
          {note ? <span className="text-[var(--pg-dim)]"> {note}</span> : null}
        </span>
        {hint ? (
          <span className="text-[11.5px] leading-snug text-[var(--pg-dim)]">
            {hint}
          </span>
        ) : null}
      </span>
      <DropdownMenu.ItemIndicator className="mt-0.5 flex-none">
        <Check className="size-4" aria-hidden />
      </DropdownMenu.ItemIndicator>
    </>
  );
}
const choice = cn(menuItem, "items-start");

/** The mono tag on a starter prompt that highlights server-side macros or follow-up mutations. */
function SuggestionTag({ tag }: { tag: PromptTag }) {
  return (
    <span
      className={cn(
        "flex-none font-mono text-[11px]",
        tag === "macro" ? "text-[var(--wb-amber)]" : "text-[var(--pg-dim)]",
      )}
      title={
        tag === "macro"
          ? "One macro line from the model, expanded into standard components on the .NET server by MacroExpander"
          : "Run right after another prompt to test incremental in-place updates"
      }
    >
      {tag}
    </span>
  );
}

/**
 * The composer, pinned under the conversation (or centered on the landing, with starter cards above it): the
 * prompt box in two rows, the prompt above and under it the Design menu (design system, format, starter
 * prompts), the model picker and Build or Stop. Under the box, until the visitor has asked something, the
 * way in without a model.
 */
export function Composer({
  landing = false,
  noAILine = true,
  hasJsonDraft = false,
  disabledReason = null,
  empty,
  mcpRegistry = null,
  onSent,
  onStartWithoutAI,
  onOpenCatalog,
  onOpenProviders,
  newChatRef,
}: {
  /** The empty chat's landing: starter cards above the box, centered, instead of the chips. */
  landing?: boolean;
  /** "Or start without AI" under the box; off while the editor is already open. */
  noAILine?: boolean;
  /** True when a hand-edited JSON draft is open or resumable (e.g. after tapping Back on mobile). */
  hasJsonDraft?: boolean;
  /** Non-null when the active catalog/rail cannot execute prompts (e.g. Code Analyzer with Glider disabled). */
  disabledReason?: string | null;
  empty: boolean;
  mcpRegistry?: McpRegistrySnapshot | null;
  onSent: () => void;
  onStartWithoutAI: () => void;
  onOpenCatalog?: () => void;
  onOpenProviders?: () => void;
  newChatRef?: MutableRefObject<(() => void) | null>;
}) {
  const {
    rail,
    model,
    setModel,
    format,
    setFormat,
    validationMode,
    setValidationMode,
    models,
    modelsLoaded,
    catalogId,
  } = useMode();
  const designSystem = useDesignSystem();
  const { send, running } = useSend();
  const { agent } = useAgent({ agentId: "default", updates: [] });
  const { client } = useAguiClient();
  const [text, setText] = useState("");
  const [queued, setQueued] = useState<string | null>(null);
  const box = useRef<HTMLTextAreaElement>(null);
  const chips = useRef<HTMLUListElement>(null);
  const noteId = useId();
  const compact = useCompact();
  const narrow = useNarrow();
  // The prompts to start from belong to an empty chat. After a conversation, the box is for a
  // follow-up and stands alone ("Try a prompt" in the Design menu still lists them).
  const suggest = empty && !landing;
  useTwoRows(chips, suggest);
  // The menus portal into the playground's root rather than <body>: their colours are scoped to `.pg-root`.
  const wrap = useRef<HTMLDivElement>(null);
  const [portal, setPortal] = useState<HTMLElement | null>(null);
  // A choice or a starter prompt hands the focus back to the prompt, not to the button that opened the menu.
  // Not on a touch screen, where the keyboard would come up over the answer.
  const toPrompt = useRef(false);
  const touched = useRef(false);
  const onMenuClose = (e: Event) => {
    const handBack = toPrompt.current && !touched.current;
    toPrompt.current = false;
    if (!handBack) return;
    e.preventDefault();
    box.current?.focus();
  };
  useEffect(() => {
    setPortal(wrap.current?.closest<HTMLElement>(".pg-root") ?? null);
  }, []);
  const [menuOpen, setMenuOpen] = useState(false);
  const [showAllStarters, setShowAllStarters] = useState(false);
  useEffect(() => {
    setShowAllStarters(false);
  }, [catalogId]);
  // On a phone, the Design menu shows a list in place of its entries; elsewhere lists open beside it.
  const [list, setList] = useState<List | null>(null);
  const shown = narrow ? list : null;
  const menuRef = useRef<HTMLDivElement>(null);
  const lastList = useRef<List | null>(null);
  // Whether the menu was last driven from the keyboard rather than a pointer.
  const keyed = useRef(false);
  // From the keyboard, into a list the focus goes to its first choice and back out to the entry that opened it.
  // From a pointer (a tap on a phone), to the menu itself, so no row lights up that was not touched.
  useEffect(() => {
    const content = menuRef.current;
    if (!menuOpen || !content) {
      lastList.current = null;
      return;
    }
    const back = lastList.current;
    lastList.current = shown;
    if (!shown && !back) return;
    const to = !keyed.current
      ? content
      : shown
        ? content.querySelector<HTMLElement>(
            '[role^="menuitem"]:not([data-menu-back]):not([data-disabled])',
          )
        : content.querySelector<HTMLElement>(`[data-opens="${back}"]`);
    to?.focus();
  }, [menuOpen, shown]);

  // The queued prompt goes out once the run it waited for has ended.
  useEffect(() => {
    if (running || !queued) return;
    setQueued(null);
    onSent();
    void send(queued);
  }, [running, queued, send, onSent]);

  const promptBlocked = Boolean(disabledReason);

  const go = (prompt: string) => {
    if (promptBlocked) return;
    const clean = prompt.trim();
    if (!clean) return;
    if (running) {
      setQueued(clean);
      return;
    }
    onSent();
    void send(clean);
  };

  const submit = (e?: SubmitEvent<HTMLFormElement>) => {
    e?.preventDefault();
    if (promptBlocked) return;
    if (!text.trim()) {
      box.current?.focus();
      return;
    }
    go(text);
    setText("");
  };

  const stop = () => {
    const cur = runStore.current();
    if (cur?.status === "running") runStore.endRun(cur.id, "stopped");
    const live = client.getAgent("default") ?? agent;
    if (live?.isRunning) client.stopAgent({ agent: live });
  };

  const switchCatalog = useSwitchCatalog(() => setQueued(null));

  // Starts over: stops a run, empties the chat and its runs and forgets the saved session.
  // A fresh thread id keeps the runtime from bringing the old thread's events back.
  const newChat = () => {
    stop();
    setQueued(null);
    setText("");
    const live = client.getAgent("default") ?? agent;
    if (live) {
      live.setMessages([]);
      live.threadId = crypto.randomUUID();
    }
    runStore.reset();
    forgetChat(catalogId);
    box.current?.focus();
  };

  useLayoutEffect(() => {
    if (!newChatRef) return;
    newChatRef.current = newChat;
    return () => {
      newChatRef.current = null;
    };
  });

  const onKeyDown = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === "Enter" && !e.shiftKey && !e.nativeEvent.isComposing) {
      e.preventDefault();
      submit();
    }
  };

  const formatLabel =
    FORMAT_OPTIONS.find((f) => f.id === format)?.label ?? "Express";
  const strict = validationMode === "strict";
  const validationOption =
    VALIDATION_MODE_OPTIONS.find((v) => v.id === validationMode) ??
    VALIDATION_MODE_OPTIONS[0];
  const currentModelChoice = models.find((m) => m.id === model);
  const currentModelLabel =
    modelLabel(model, models) ||
    (models.length ? "Select model" : modelsLoaded ? "No model" : "Loading…");
  const mobileModelLabel = compactModelLabel(currentModelLabel) || currentModelLabel;
  const currentCatalog =
    CATALOG_CHOICES.find((c) => c.id === catalogId) ?? CATALOG_CHOICES[0];
  const showCompilerOptions = rail === "a2ui" || rail === "auto";
  const showNoAiHandEdit = empty && noAILine && showCompilerOptions;

  const [animateLandingRise] = useState(() => !landingRisePlayed);
  useEffect(() => {
    landingRisePlayed = true;
  }, []);
  const riseClass = animateLandingRise ? "wb-rise" : undefined;

  // Collapse the expanded prompt list whenever switching protocol rails or catalogs.
  useEffect(() => {
    setShowAllStarters(false);
  }, [rail, catalogId]);

  const starters = startersForRail(rail, catalogId, mcpRegistry);
  const suggestions = suggestionsForRail(rail, catalogId, mcpRegistry);
  const groupedPrompts = groupedPromptsForRail(
    rail,
    catalogId,
    mcpRegistry,
    !empty,
  );
  const extraGroupedPrompts = groupedExtraPromptsForRail(
    rail,
    catalogId,
    mcpRegistry,
    !empty,
  );

  // What the menus open: catalog, design system, format, validation policy, model pickers, and starter prompts.
  const lists: Record<List, ReactNode> = {
    catalog: (
      <DropdownMenu.RadioGroup
        value={catalogId}
        onValueChange={(v) => {
          toPrompt.current = true;
          switchCatalog(v as CatalogChoiceId);
        }}
      >
        {CATALOG_CHOICES.map((c) => (
          <DropdownMenu.RadioItem
            key={c.id}
            value={c.id}
            data-catalog-choice={c.id}
            className={choice}
          >
            <Boxes className="mt-[2px] size-4 flex-none" aria-hidden />
            <Choice label={c.label} hint={c.hint} />
          </DropdownMenu.RadioItem>
        ))}
      </DropdownMenu.RadioGroup>
    ),
    "design-system": (
      <DropdownMenu.RadioGroup
        value={designSystem.id}
        onValueChange={(v) => {
          toPrompt.current = true;
          designSystem.setId(v as DesignSystemId);
        }}
      >
        {DESIGN_SYSTEMS.map((d) => (
          <DropdownMenu.RadioItem
            key={d.id}
            value={d.id}
            data-design-system={d.id}
            className={choice}
          >
            <DesignSystemLogo id={d.id} className="mt-[2px] size-4" />
            <Choice
              label={d.label}
              note={showCompilerOptions ? d.note : undefined}
              hint={showCompilerOptions ? d.hint : SANDBOX_THEME_HINTS[d.id]}
            />
          </DropdownMenu.RadioItem>
        ))}
      </DropdownMenu.RadioGroup>
    ),
    model:
      models.length === 0 ? (
        <div className="px-2.5 py-2 text-[12.5px] text-[var(--pg-dim)]">
          {modelsLoaded
            ? "No models connected — start the .NET host or configure a provider."
            : "Loading configured models…"}
        </div>
      ) : (
        <DropdownMenu.RadioGroup
          value={model}
          onValueChange={(v) => {
            toPrompt.current = true;
            setModel(v as ModelId);
          }}
        >
          {models.map((m) => {
            const hasResponsesNote = m.note?.toLowerCase().includes("responses");
            const noteText =
              m.apiMode === "responses" && !hasResponsesNote
                ? m.note
                  ? `${m.note} · Responses API`
                  : "Responses API"
                : m.note;
            return (
              <DropdownMenu.RadioItem
                key={m.id}
                value={m.id}
                data-model={m.id}
                disabled={!m.available}
                className={choice}
              >
                <ModelLogo id={m.model ?? m.id} />
                <Choice
                  label={m.label}
                  note={noteText}
                  hint={!m.available && m.reason ? m.reason : undefined}
                />
              </DropdownMenu.RadioItem>
            );
          })}
        </DropdownMenu.RadioGroup>
      ),
    format: (
      <DropdownMenu.RadioGroup
        value={format}
        onValueChange={(v) => {
          toPrompt.current = true;
          setFormat(v as Format);
        }}
      >
        {FORMAT_OPTIONS.map((f) => (
          <DropdownMenu.RadioItem
            key={f.id}
            value={f.id}
            data-format={f.id}
            className={choice}
          >
            <Choice label={f.label} hint={f.hint} />
          </DropdownMenu.RadioItem>
        ))}
      </DropdownMenu.RadioGroup>
    ),
    validation: (
      <DropdownMenu.RadioGroup
        value={validationMode}
        onValueChange={(v) => {
          toPrompt.current = true;
          setValidationMode(v as ValidationMode);
        }}
      >
        {VALIDATION_MODE_OPTIONS.map((v) => (
          <DropdownMenu.RadioItem
            key={v.id}
            value={v.id}
            data-validation-choice={v.id}
            className={choice}
          >
            {v.id === "strict" ? (
              <ShieldAlert className="mt-[2px] size-4 flex-none" aria-hidden />
            ) : (
              <Wrench className="mt-[2px] size-4 flex-none" aria-hidden />
            )}
            <Choice label={v.label} hint={v.hint} />
          </DropdownMenu.RadioItem>
        ))}
      </DropdownMenu.RadioGroup>
    ),
    prompts: groupedPrompts.map((group, groupIndex) => (
      <DropdownMenu.Group key={group.category}>
        {groupIndex > 0 ? <DropdownMenu.Separator className={rule} /> : null}
        <DropdownMenu.Label className="px-2.5 pb-1 pt-1.5 text-[11.5px] font-medium text-[var(--pg-dim)]">
          {group.category}
        </DropdownMenu.Label>
        {group.items.map((s) => (
          <DropdownMenu.Item
            key={s.id}
            disabled={promptBlocked}
            onSelect={() => {
              toPrompt.current = true;
              go(s.prompt);
            }}
            className={cn(
              menuItem,
              s.hint ? "items-start" : undefined,
              "data-[disabled]:pointer-events-none data-[disabled]:opacity-45",
            )}
          >
            <s.Icon className="mt-0.5 size-4 flex-none" aria-hidden />
            <span className="flex min-w-0 flex-1 flex-col gap-0.5">
              <span className="leading-snug">{s.title}</span>
              {s.hint ? (
                <span className="truncate text-[11.5px] leading-snug text-[var(--pg-dim)]">
                  {s.hint}
                </span>
              ) : null}
            </span>
            {s.tag ? <SuggestionTag tag={s.tag} /> : null}
          </DropdownMenu.Item>
        ))}
      </DropdownMenu.Group>
    )),
  };

  const extraPromptCount = extraGroupedPrompts.reduce(
    (sum, group) => sum + group.items.length,
    0,
  );

  return (
    <div
      ref={wrap}
      data-landing={landing || undefined}
      className={cn(
        "wb-composer relative flex-none",
        landing ? "pt-6" : "pb-4 pt-2 max-[899px]:pb-3",
      )}
    >
      <div
        className={cn(
          "mx-auto w-full px-8 max-[1279px]:px-6 max-[899px]:px-4",
          landing ? "max-w-[728px]" : "max-w-[844px]",
        )}
      >
        {landing ? (
          <div className="mb-3.5" data-wb-starters>
            <h2 className="sr-only">Try one</h2>
            <ul className="grid grid-cols-2 gap-2 max-[599px]:grid-cols-1">
              {starters.map((s, i) => (
                <li
                  key={s.id}
                  className={riseClass}
                  style={
                    animateLandingRise
                      ? ({ "--rise": i + 3 } as React.CSSProperties)
                      : undefined
                  }
                >
                  <button
                    type="button"
                    disabled={promptBlocked}
                    title={disabledReason ?? undefined}
                    data-suggestion={s.prompt}
                    onClick={() => go(s.prompt)}
                    className={cn(
                      "group flex h-full w-full items-center gap-3 rounded-[10px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-3 py-2.5 text-left text-[13.5px] leading-snug text-foreground/85 shadow-[0_10px_30px_-16px_var(--pg-shadow)] transition-[border-color,color,box-shadow] enabled:hover:border-[var(--wb-violet-line)] enabled:hover:text-foreground disabled:cursor-not-allowed disabled:opacity-50",
                      focusRing,
                    )}
                  >
                    <span
                      aria-hidden
                      className="grid size-8 flex-none place-items-center rounded-[6px] bg-[var(--pg-raised)] text-foreground/75 transition-colors group-enabled:group-hover:bg-primary group-enabled:group-hover:text-primary-foreground"
                    >
                      <s.Icon className="size-4" strokeWidth={1.75} />
                    </span>
                    <span className="min-w-0 flex-1">{s.title}</span>
                  </button>
                </li>
              ))}
            </ul>
            {extraPromptCount > 0 && !promptBlocked ? (
              <>
                <div className="mt-2.5 flex justify-center">
                  <button
                    type="button"
                    data-wb-more-examples
                    aria-expanded={showAllStarters}
                    onClick={() => setShowAllStarters((prev) => !prev)}
                    className={cn(
                      "inline-flex min-h-8 max-[899px]:min-h-11 items-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3 py-1.5 text-[12px] font-medium text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground",
                      focusRing,
                    )}
                  >
                    {showAllStarters
                      ? "Fewer example prompts"
                      : `More example prompts (${extraPromptCount})`}
                    <ChevronDown
                      className={cn(
                        "size-3.5 transition-transform duration-200 motion-reduce:transition-none",
                        showAllStarters && "rotate-180",
                      )}
                      aria-hidden
                    />
                  </button>
                </div>
                <div
                  className="wb-disclosure"
                  data-open={showAllStarters || undefined}
                  data-wb-all-examples={showAllStarters || undefined}
                  inert={!showAllStarters || undefined}
                  aria-hidden={!showAllStarters || undefined}
                >
                  <div>
                    <div className="space-y-3 pt-3">
                      {extraGroupedPrompts.map((group) => (
                        <div key={group.category}>
                          <h3 className="mb-1.5 flex items-center justify-between px-1 text-[12px] font-medium text-[var(--pg-dim)]">
                            <span>{group.category}</span>
                            <span className="font-mono text-[11px] tabular-nums text-[var(--pg-faint)]">
                              {group.items.length}
                            </span>
                          </h3>
                          <ul className="grid grid-cols-2 gap-2 max-[599px]:grid-cols-1">
                            {group.items.map((item) => (
                              <li key={item.id}>
                                <button
                                  type="button"
                                  disabled={promptBlocked}
                                  title={disabledReason ?? undefined}
                                  data-suggestion={item.prompt}
                                  onClick={() => go(item.prompt)}
                                  className={cn(
                                    "group flex h-full w-full items-start gap-3 rounded-[10px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3 py-2.5 text-left text-[13px] leading-snug text-foreground/85 transition-[border-color,color,box-shadow] enabled:hover:border-[var(--wb-violet-line)] enabled:hover:text-foreground disabled:cursor-not-allowed disabled:opacity-50",
                                    focusRing,
                                  )}
                                >
                                  <span
                                    aria-hidden
                                    className="mt-0.5 grid size-7 flex-none place-items-center rounded-[6px] bg-[var(--pg-raised)] text-foreground/75 transition-colors group-enabled:group-hover:bg-primary group-enabled:group-hover:text-primary-foreground"
                                  >
                                    <item.Icon
                                      className="size-3.5"
                                      strokeWidth={1.75}
                                    />
                                  </span>
                                  <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                                    <span className="flex items-center gap-1.5 font-medium text-foreground">
                                      <span className="truncate">
                                        {item.title}
                                      </span>
                                      {item.tag ? (
                                        <SuggestionTag tag={item.tag} />
                                      ) : null}
                                    </span>
                                    {item.hint ? (
                                      <span className="line-clamp-1 text-[11.5px] text-[var(--pg-dim)]">
                                        {item.hint}
                                      </span>
                                    ) : null}
                                  </span>
                                </button>
                              </li>
                            ))}
                          </ul>
                        </div>
                      ))}
                    </div>
                  </div>
                </div>
              </>
            ) : null}
          </div>
        ) : null}
        {suggest ? (
          <div className="mb-2.5" data-wb-chips-wrap>
            <h2 className="sr-only">Try one</h2>
            {/* At most two rows, so the conversation keeps its room: the prompts that would start a third are hidden.
                In a small frame, one row that scrolls sideways (compact.css). */}
            <ul ref={chips} className="flex flex-wrap gap-1.5" data-wb-chips>
              {suggestions.map((s) => (
                <li key={s.id} className="min-w-0 max-w-full">
                  <button
                    type="button"
                    disabled={promptBlocked}
                    title={disabledReason ?? undefined}
                    data-suggestion={s.prompt}
                    onClick={() => go(s.prompt)}
                    className={cn(
                      "flex max-w-full items-center gap-2 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3 py-1.5 text-[13px] leading-snug text-[var(--pg-dim)] transition-colors enabled:hover:border-[var(--pg-line-strong)] enabled:hover:bg-[var(--pg-raised)] enabled:hover:text-foreground disabled:cursor-not-allowed disabled:opacity-50",
                      focusRing,
                    )}
                  >
                    <span className="truncate">{s.title}</span>
                    {s.tag ? <SuggestionTag tag={s.tag} /> : null}
                  </button>
                </li>
              ))}
            </ul>
          </div>
        ) : null}

        {queued ? (
          <div
            role="status"
            className="mb-2 flex items-center gap-3 text-[13px] text-[var(--pg-dim)]"
          >
            <span className="min-w-0 truncate">
              Next: <span className="text-foreground">{queued}</span>. It sends
              when this answer is done.
            </span>
            <button
              type="button"
              onClick={() => {
                setText(queued);
                setQueued(null);
              }}
              className={cn(
                "ml-auto flex-none rounded-[6px] border border-[var(--pg-line)] px-2 py-0.5 text-[12px] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground",
                focusRing,
              )}
            >
              Cancel
            </button>
          </div>
        ) : null}

        <form
          onSubmit={submit}
          aria-label="Ask for a UI"
          style={
            landing && animateLandingRise
              ? ({ "--rise": 7 } as React.CSSProperties)
              : undefined
          }
          onClick={(e) => {
            // A click on the box's padding goes to the prompt, as in any two-row composer.
            if (e.target === e.currentTarget) box.current?.focus();
          }}
          className={cn(
            "wb-prompt @container flex flex-col gap-1 rounded-[10px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] p-2 shadow-[0_10px_30px_-12px_var(--pg-shadow)] transition-[border-color,box-shadow] hover:border-[var(--wb-violet-line)] has-[textarea:focus-visible]:border-[var(--wb-violet-ring)] has-[textarea:focus-visible]:shadow-[0_0_0_3px_var(--wb-blue-wash),0_10px_30px_-12px_var(--pg-shadow)]",
            landing && riseClass,
          )}
        >
          <label htmlFor="wb-prompt" className="sr-only">
            What should the agent build?
          </label>
          <textarea
            id="wb-prompt"
            ref={box}
            value={text}
            disabled={promptBlocked}
            onChange={(e) => setText(e.target.value)}
            onKeyDown={onKeyDown}
            rows={1}
            aria-describedby={noteId}
            placeholder={
              disabledReason
                ? disabledReason
                : rail === "mcp-apps"
                  ? compact || narrow
                    ? "Ask a connected MCP App"
                    : "Ask a connected MCP App, like checking Melbourne weather"
                  : rail === "intelligent-ui"
                    ? compact || narrow
                      ? "Ask for an interactive widget"
                      : "Ask for an interactive HTML/SVG/JS widget, calculator, or simulation"
                    : rail === "auto"
                      ? compact || narrow
                        ? "Ask anything (auto-routed)"
                        : "Ask anything — the router picks Text, A2UI, Intelligent UI, or MCP Apps"
                      : catalogId === "code-analyzer"
                        ? compact || narrow
                          ? "Ask about this .NET workspace"
                          : "Ask about health, diagnostics, package drift, semantic queries, or diff previews"
                        : compact || narrow
                          ? "Ask for a UI, like a ramen map"
                          : "Ask for a UI, like a map of ramen spots in Osaka"
            }
            className="block max-h-[220px] min-h-[52px] w-full min-w-0 resize-none bg-transparent px-2.5 pb-1 pt-1.5 text-[15.5px] leading-[1.5] text-foreground outline-none [field-sizing:content] placeholder:text-[13px] placeholder:text-[var(--pg-faint)] disabled:cursor-not-allowed disabled:opacity-60 max-[899px]:text-[16px] max-[899px]:leading-[1.4]"
          />
          <p id={noteId} className="sr-only">
            Enter builds it. Shift and Enter adds a line. While a run is going,
            Enter queues the prompt.
          </p>
          {/* The second row (≤4 controls): Design System + contextual Compiler on the left, Model + Build on the right. */}
          <div className="flex min-w-0 items-center gap-1">
            <DropdownMenu.Root>
              <DropdownMenu.Trigger
                aria-label={`${
                  rail === "mcp-apps"
                    ? "Host style tokens"
                    : rail === "intelligent-ui"
                      ? "Sandbox theme tokens"
                      : "Design system"
                }: ${designSystemLabel(designSystem.id)}`}
                title={`${
                  rail === "mcp-apps"
                    ? "Host style tokens"
                    : rail === "intelligent-ui"
                      ? "Sandbox theme tokens"
                      : "Design system"
                }: ${designSystemLabel(designSystem.id)}`}
                data-wb-design-system
                className={cn(
                  pickerTrigger,
                  focusRing,
                  "flex-none overflow-hidden max-[899px]:min-w-11 max-[899px]:justify-center",
                )}
              >
                <span className="pick-logo inline-flex flex-none">
                  <DesignSystemLogo id={designSystem.id} className="size-3.5" />
                </span>
                <span className="truncate @[420px]:hidden">
                  {SHORT_DESIGN_SYSTEM_LABEL[designSystem.id]}
                </span>
                <span className="hidden truncate @[420px]:inline @[420px]:max-w-[14ch] @[520px]:max-w-none">
                  {designSystemLabel(designSystem.id)}
                </span>
                <ChevronDown className="size-3.5 flex-none opacity-60" aria-hidden />
              </DropdownMenu.Trigger>
              <DropdownMenu.Portal container={portal}>
                <DropdownMenu.Content
                  side="top"
                  align="start"
                  sideOffset={8}
                  onPointerDown={(e) => {
                    touched.current = e.pointerType === "touch";
                  }}
                  onKeyDown={() => {
                    touched.current = false;
                  }}
                  onCloseAutoFocus={onMenuClose}
                  className={cn(menu, "w-[19rem]")}
                >
                  <DropdownMenu.Label className="px-2 pb-1 pt-1.5 text-[12px] font-medium text-[var(--pg-dim)]">
                    {rail === "mcp-apps"
                      ? "Host style tokens"
                      : rail === "intelligent-ui"
                        ? "Sandbox theme tokens"
                        : "Design system"}
                  </DropdownMenu.Label>
                  <p className="px-2 pb-1.5 text-[11.5px] leading-snug text-[var(--pg-faint)]">
                    {rail === "mcp-apps"
                      ? "Forwarded as CSS variables to isolated ui:// MCP Apps."
                      : rail === "intelligent-ui"
                        ? "Injected as CSS variables into the isolated HTML/JS sandbox."
                        : "Swaps component libraries live without re-running the model."}
                  </p>
                  {lists["design-system"]}
                </DropdownMenu.Content>
              </DropdownMenu.Portal>
            </DropdownMenu.Root>

            {showCompilerOptions ? (
              <DropdownMenu.Root
                open={menuOpen}
                onOpenChange={(open) => {
                  setMenuOpen(open);
                  if (open) setList(null);
                }}
              >
                <DropdownMenu.Trigger
                  aria-label={`A2UI compiler options: ${formatLabel}, ${validationOption.shortLabel}`}
                  title={`A2UI compiler: ${formatLabel} · ${validationOption.label}`}
                  data-wb-plus
                  data-wb-compiler
                  data-validation-mode={validationMode}
                  className={cn(
                    pickerTrigger,
                    focusRing,
                    strict &&
                      "border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-[var(--wb-amber)] hover:text-[var(--wb-amber)]",
                  )}
                >
                  {strict ? (
                    <ShieldAlert className="size-3.5" aria-hidden />
                  ) : (
                    <CodeXml className="size-3.5 opacity-75" aria-hidden />
                  )}
                  <span>{formatLabel}</span>
                  {strict ? (
                    <span className="hidden font-mono text-[11px] @[400px]:inline">
                      · Strict
                    </span>
                  ) : null}
                  <ChevronDown className="size-3.5 opacity-60" aria-hidden />
                </DropdownMenu.Trigger>
                <DropdownMenu.Portal container={portal}>
                  <DropdownMenu.Content
                    ref={menuRef}
                    side="top"
                    align="start"
                    sideOffset={8}
                    onPointerDown={(e) => {
                      keyed.current = false;
                      touched.current = e.pointerType === "touch";
                    }}
                    onKeyDown={(e) => {
                      keyed.current = true;
                      if (shown && e.key === "ArrowLeft") {
                        e.preventDefault();
                        setList(null);
                      }
                    }}
                    onCloseAutoFocus={onMenuClose}
                    className={cn(
                      menu,
                      "max-[639px]:w-[19rem]",
                      shown === "prompts" &&
                        "wb-scroll max-h-[min(70vh,28rem)] overflow-y-auto",
                    )}
                  >
                    {shown ? (
                      <>
                        <DropdownMenu.Item
                          data-menu-back
                          onSelect={(e) => {
                            e.preventDefault();
                            setList(null);
                          }}
                          className={cn(menuItem, "font-medium")}
                        >
                          <ChevronLeft aria-hidden />
                          {LIST_TITLE[shown]}
                        </DropdownMenu.Item>
                        <DropdownMenu.Separator className={rule} />
                        {lists[shown]}
                      </>
                    ) : (
                      <>
                        <DropdownMenu.Label className="px-2 pb-0.5 pt-1.5 text-[12px] font-medium text-[var(--pg-dim)]">
                          A2UI compiler
                        </DropdownMenu.Label>
                        <p className="px-2 pb-1.5 text-[11.5px] leading-snug text-[var(--pg-faint)]">
                          Express streams compact lines; Repair auto-fixes schema errors.
                        </p>
                        <Opens
                          list="format"
                          icon={<CodeXml aria-hidden />}
                          value={formatLabel}
                          inPlace={narrow}
                          onOpen={setList}
                          portal={portal}
                        >
                          {lists.format}
                        </Opens>
                        <Opens
                          list="validation"
                          icon={
                            strict ? (
                              <ShieldAlert aria-hidden />
                            ) : (
                              <Wrench aria-hidden />
                            )
                          }
                          value={validationOption.shortLabel}
                          inPlace={narrow}
                          onOpen={setList}
                          portal={portal}
                        >
                          {lists.validation}
                        </Opens>
                        {rail === "a2ui" && !landing ? (
                          <Opens
                            list="catalog"
                            icon={<Boxes aria-hidden />}
                            value={currentCatalog.shortLabel}
                            inPlace={narrow}
                            onOpen={setList}
                            portal={portal}
                          >
                            {lists.catalog}
                          </Opens>
                        ) : null}
                        <DropdownMenu.Separator className={rule} />
                        <Opens
                          list="prompts"
                          icon={<Lightbulb aria-hidden />}
                          inPlace={narrow}
                          onOpen={setList}
                          portal={portal}
                          subContentClassName="wb-scroll w-[22rem] max-h-[min(70vh,28rem)] overflow-y-auto"
                        >
                          {lists.prompts}
                        </Opens>
                        {onOpenCatalog ? (
                          <DropdownMenu.Item
                            data-inspect-catalog
                            onSelect={() => {
                              onOpenCatalog();
                            }}
                            className={menuItem}
                          >
                            <BookOpen aria-hidden />
                            Inspect catalog &amp; prompt
                          </DropdownMenu.Item>
                        ) : null}
                      </>
                    )}
                  </DropdownMenu.Content>
                </DropdownMenu.Portal>
              </DropdownMenu.Root>
            ) : (
              <DropdownMenu.Root>
                <DropdownMenu.Trigger
                  aria-label="Try a prompt"
                  title="Try an example prompt for this protocol"
                  data-wb-prompts-trigger
                  className={cn(pickerTrigger, focusRing)}
                >
                  <Lightbulb className="size-3.5 opacity-75" aria-hidden />
                  <span>Prompts</span>
                  <ChevronDown className="size-3.5 opacity-60" aria-hidden />
                </DropdownMenu.Trigger>
                <DropdownMenu.Portal container={portal}>
                  <DropdownMenu.Content
                    side="top"
                    align="start"
                    sideOffset={8}
                    onPointerDown={(e) => {
                      touched.current = e.pointerType === "touch";
                    }}
                    onKeyDown={() => {
                      touched.current = false;
                    }}
                    onCloseAutoFocus={onMenuClose}
                    className={cn(
                      menu,
                      "wb-scroll max-h-[min(70vh,28rem)] w-[21rem] overflow-y-auto max-[639px]:w-[19rem]",
                    )}
                  >
                    <DropdownMenu.Label className="px-2 pb-1 pt-1.5 text-[12px] font-medium text-[var(--pg-dim)]">
                      Try a prompt
                    </DropdownMenu.Label>
                    {lists.prompts}
                  </DropdownMenu.Content>
                </DropdownMenu.Portal>
              </DropdownMenu.Root>
            )}

            <div className="ml-auto flex min-w-0 items-center gap-1">
              <DropdownMenu.Root>
                <DropdownMenu.Trigger
                  aria-label={`Model: ${currentModelLabel}`}
                  data-wb-model
                  className={cn(
                    pickerTriggerBase,
                    focusRing,
                    "inline-flex min-w-0 shrink overflow-hidden",
                  )}
                >
                  <span className="pick-logo inline-flex flex-none">
                    <ModelLogo id={currentModelChoice?.model ?? model} small />
                  </span>
                  <span className="inline min-w-0 max-w-[16ch] truncate @[440px]:hidden">
                    {mobileModelLabel}
                  </span>
                  <span className="hidden min-w-0 truncate @[440px]:inline @[440px]:max-w-[22ch] @[560px]:max-w-[34ch]">
                    {currentModelLabel}
                  </span>
                  <ChevronDown
                    className="size-3.5 flex-none opacity-60"
                    aria-hidden
                  />
                </DropdownMenu.Trigger>
                <DropdownMenu.Portal container={portal}>
                  <DropdownMenu.Content
                    side="top"
                    align="end"
                    sideOffset={8}
                    onPointerDown={(e) => {
                      touched.current = e.pointerType === "touch";
                    }}
                    onKeyDown={() => {
                      touched.current = false;
                    }}
                    onCloseAutoFocus={onMenuClose}
                    className={cn(menu, "max-[639px]:w-[17rem]")}
                  >
                    <DropdownMenu.Label className="px-2 pb-1 pt-1.5 text-[12px] font-medium text-[var(--pg-dim)]">
                      Model
                    </DropdownMenu.Label>
                    {lists.model}
                    {onOpenProviders ? (
                      <>
                        <DropdownMenu.Separator className={rule} />
                        <DropdownMenu.Item
                          data-manage-providers
                          onSelect={() => {
                            onOpenProviders();
                          }}
                          className={menuItem}
                        >
                          <Cpu aria-hidden />
                          Manage providers…
                        </DropdownMenu.Item>
                      </>
                    ) : null}
                  </DropdownMenu.Content>
                </DropdownMenu.Portal>
              </DropdownMenu.Root>
              {running ? (
                <button
                  type="button"
                  onClick={stop}
                  data-stop
                  aria-label="Stop"
                  title="Stop"
                  className={cn(
                    "ml-0.5 inline-flex size-8 flex-none items-center justify-center rounded-[6px] bg-[var(--pg-raised)] text-foreground transition-colors hover:bg-[var(--pg-line-strong)] max-[899px]:size-11",
                    focusRing,
                  )}
                >
                  <Square className="size-3 fill-current" aria-hidden />
                </button>
              ) : (
                <button
                  type="submit"
                  disabled={promptBlocked}
                  data-build
                  aria-label="Build it"
                  title={disabledReason ?? "Build it"}
                  className={cn(
                    "ml-0.5 inline-flex size-8 flex-none items-center justify-center rounded-[6px] transition-[background-color,color,transform] enabled:active:scale-95 disabled:cursor-not-allowed disabled:opacity-40 max-[899px]:size-11",
                    text.trim() && !promptBlocked
                      ? "bg-primary text-primary-foreground hover:opacity-90"
                      : "text-[var(--pg-faint)]",
                    focusRing,
                  )}
                >
                  <ArrowUp className="size-4" strokeWidth={2.25} aria-hidden />
                </button>
              )}
            </div>
          </div>
        </form>

        {/* Under the prompt, until the visitor has asked something: keyless ways in (hand-editing & /watch replay). */}
        {empty && (showNoAiHandEdit || landing) ? (
          <p
            className={cn(
              "mt-1 flex flex-wrap items-center gap-x-1.5 text-[13px] leading-snug text-[var(--pg-dim)] max-[899px]:gap-x-2 max-[899px]:text-[12.5px]",
              landing
                ? cn(riseClass, "mt-2 justify-center text-center")
                : "pl-1",
            )}
            style={
              landing && animateLandingRise
                ? ({ "--rise": 8 } as React.CSSProperties)
                : undefined
            }
            data-wb-no-ai-line
          >
            {modelsLoaded && models.length === 0 ? (
              <span>No model configured —</span>
            ) : (
              <span>Or</span>
            )}
            {showNoAiHandEdit ? (
              <>
                <button
                  type="button"
                  onClick={onStartWithoutAI}
                  data-start-without-ai
                  className={cn(
                    "inline-flex items-center rounded-sm py-1 max-[899px]:min-h-11 max-[899px]:px-1 font-medium text-foreground underline decoration-[var(--pg-line-strong)] underline-offset-4 hover:decoration-foreground",
                    focusRing,
                  )}
                >
                  {hasJsonDraft ? "resume JSON editor" : "start without AI"}
                </button>
                <span className="text-[var(--pg-faint)]" aria-hidden>
                  ·
                </span>
              </>
            ) : null}
            <Link
              href="/watch"
              data-watch-replay-link
              className={cn(
                "inline-flex items-center rounded-sm py-1 max-[899px]:min-h-11 max-[899px]:px-1 font-medium text-foreground underline decoration-[var(--pg-line-strong)] underline-offset-4 hover:decoration-foreground",
                focusRing,
              )}
            >
              watch a recorded build
            </Link>
          </p>
        ) : null}
      </div>
    </div>
  );
}
