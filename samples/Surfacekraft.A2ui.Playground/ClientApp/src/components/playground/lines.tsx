"use client";

/**
 * What the writes pane shows, and the link between a line and the
 * component it made in the conversation.
 *
 *  - `Shown`: the numbered lines for the run on screen. Live while the model
 *    writes (the agent's `compose:component` events), as written once it is
 *    done, or decompiled from the surface by `POST /api/express` when no
 *    model wrote any (a template, a hand edit, a run from an earlier visit).
 *  - `LinkContext`: the component id under the pointer or keyboard focus, on
 *    either side, and the one pinned with Enter or a click.
 */
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
} from "react";
import {
  identifierRenames,
  lineId,
  splitStatements,
} from "@/lib/express-lines";
import { latestComponents } from "@/lib/run-store";
import type { A2UIOp, RunLine, RunRecord } from "@/lib/run-store";
import { useDecompiled } from "./json-tab";
import { sendable } from "./sendable";

export type LineFormat = "express" | "json";
export type LineViewMode = "authored" | "expanded";
export type ShownMacro = {
  id: string;
  macro: string;
  components: number;
  expandedIds?: string[];
};
export type ShownLine = {
  key: string;
  kind: "line" | "divider";
  text: string;
  id?: string;
  format: LineFormat;
  isMacro?: boolean;
  macroName?: string;
  n?: number;
};

export type Shown = {
  lines: ShownLine[];
  /** The format of the latest line (an Express run that fell back to JSON ends in JSON). */
  format: LineFormat;
  /** The model is writing: the block caret shows after the last line. */
  writing: boolean;
  source: "live" | "written" | "decompiled" | "recorded" | "derived" | "none";
  /** Where the lines come from, when they are not what the model wrote live. */
  note: string | null;
  /** What is happening before the first line arrives. */
  status: string | null;
  chars: number;
  /** The same surface in the other format, measured. */
  compare: { label: string; chars: number } | null;
  /** Component id -> the number of the line that defines it (its latest attempt). */
  lineOf: Map<string, number>;
  /** Whether the run authored any server-expanded macro components (FlightCard, ProductCard, ...). */
  hasMacros: boolean;
  macros: ShownMacro[];
  lineView: LineViewMode;
};

export const kChars = (n: number) =>
  n >= 1000 ? `${(n / 1000).toFixed(1)}k` : String(n);

type RawLine = Omit<ShownLine, "key" | "n">;

/** Numbers the lines (dividers take no number) and maps each component id to its line. */
export function numbered(raw: RawLine[]): {
  lines: ShownLine[];
  lineOf: Map<string, number>;
} {
  let n = 0;
  const lineOf = new Map<string, number>();
  const lines = raw.map((l, i): ShownLine => {
    if (l.kind === "divider") return { ...l, key: `d${i}` };
    n++;
    if (l.id) lineOf.set(l.id, n);
    return { ...l, key: `l${i}`, n };
  });
  return { lines, lineOf };
}

export const EMPTY_SHOWN: Shown = {
  lines: [],
  format: "express",
  writing: false,
  source: "none",
  note: null,
  status: null,
  chars: 0,
  compare: null,
  lineOf: new Map(),
  hasMacros: false,
  macros: [],
  lineView: "authored",
};

/** The surface as one createSurface, as it would be sent, and its size in JSON. */
export function sentOf(ops: A2UIOp[] | null | undefined) {
  if (!ops?.length) return null;
  const sent = sendable(ops);
  if (!sent.components) return null;
  return {
    ops: sent.ops,
    json: JSON.stringify(sent.ops),
    jsonChars: JSON.stringify(sent.ops[0]).length,
  };
}

/** Decompiled Express as lines, each mapped back to its component (ids that were not identifiers were renamed for Express). */
export function decompiledLines(express: string, ops: A2UIOp[]): RawLine[] {
  const back = new Map(
    [...identifierRenames(latestComponents(ops).map((c) => c.id))].map(
      ([id, name]) => [name, id],
    ),
  );
  // The surface header and the playground's own `_meta` bookkeeping are not lines a model writes.
  return splitStatements(express)
    .filter((text) => !/^(surface\(|\$\/_meta\/)/.test(text.trim()))
    .map((text) => {
      const name = lineId(text);
      return {
        kind: "line",
        text,
        id: name ? (back.get(name) ?? name) : undefined,
        format: "express",
      };
    });
}

const STATUS_KINDS = new Set([
  "route",
  "tool",
  "data",
  "reasoning",
  "compose",
  "skeleton",
]);
const NO_LINES: RunLine[] = [];
const NO_MACROS: ShownMacro[] = [];

/** What a run is doing: its latest step ("First token" is a timing mark, not a step). */
export const runStatus = (run: RunRecord) =>
  [...run.events]
    .toReversed()
    .find((e) => STATUS_KINDS.has(e.kind) && e.label !== "First token")
    ?.label ?? "Sending the prompt";

function macroOfId(id: string | undefined, macros: ShownMacro[]): string | undefined {
  if (!id || !macros.length) return undefined;
  for (const m of macros) {
    if (
      m.expandedIds?.includes(id) ||
      id === m.id ||
      id.startsWith(`${m.id}__`)
    ) {
      return m.macro;
    }
  }
  return undefined;
}

/**
 * The lines of a run, or of a surface no model wrote line by line (`ops`, decompiled).
 * `handEdited`: the surface came from the JSON editor, for the note.
 * `lineView`: when macros were authored, `"expanded"` decompiles the post-MacroExpander surface.
 */
export function useShownLines({
  run,
  ops,
  handEdited,
  lineView = "authored",
}: {
  run: RunRecord | undefined;
  ops: A2UIOp[] | null;
  handEdited: boolean;
  lineView?: LineViewMode;
}): Shown {
  const running = run?.status === "running";
  const written = run?.lines ?? NO_LINES;
  const macros = run?.macros ?? NO_MACROS;
  const hasMacros = useMemo(
    () => macros.length > 0 || written.some((l) => l.isMacro),
    [macros.length, written],
  );
  const wantExpanded = !running && hasMacros && lineView === "expanded";
  const needDecompile = !running && (!written.length || wantExpanded);
  const sent = useMemo(
    () => (needDecompile ? sentOf(ops) : null),
    [needDecompile, ops],
  );
  const decompiled = useDecompiled(sent ? sent.json : null);

  return useMemo<Shown>(() => {
    if (written.length && !wantExpanded) {
      const { lines, lineOf } = numbered(
        written.map((l: RunLine) => ({
          kind: l.kind,
          text: l.text,
          id:
            l.id ?? (l.kind === "line" ? lineId(l.text, l.format) : undefined),
          format: l.format ?? "express",
          isMacro: l.isMacro,
          macroName: l.isMacro ? l.component : undefined,
        })),
      );
      const format: LineFormat =
        [...written].toReversed().find((l) => l.kind === "line")?.format ??
        "express";
      const chars = written.reduce(
        (a, l) => a + (l.kind === "line" ? l.text.length : 0),
        0,
      );
      const p = run?.payload;
      const compare =
        !running && p
          ? p.format === "json"
            ? p.expressChars
              ? { label: "the same UI in Express", chars: p.expressChars }
              : null
            : { label: "the same UI as JSON", chars: p.jsonChars }
          : null;
      return {
        lines,
        lineOf,
        format,
        writing: running,
        source: running ? "live" : "written",
        note: null,
        status: null,
        chars: p && !running ? p.outputChars : chars,
        compare,
        hasMacros,
        macros,
        lineView: "authored",
      };
    }
    if (running) {
      const status =
        run?.path === "fixed"
          ? "Template picked. The model fills in data only, so it writes no lines."
          : run
            ? runStatus(run)
            : "Sending the prompt";
      return {
        ...EMPTY_SHOWN,
        writing: run?.path !== "fixed",
        source: "live",
        status,
        format: run?.format === "json" ? "json" : "express",
        hasMacros,
        macros,
        lineView: "authored",
      };
    }
    if (!sent) {
      return { ...EMPTY_SHOWN, hasMacros, macros, lineView };
    }
    const note = wantExpanded
      ? "Expanded on the .NET server by MacroExpander into standard A2UI 1.0 components."
      : run?.path === "fixed"
        ? "Decompiled from a template: the model picked it and filled in the data."
        : handEdited
          ? "Decompiled from the JSON you edited."
          : !run
            ? "Decompiled from the surface. The model's own lines are kept for runs since this page opened."
            : "Decompiled from the surface.";
    if (!decompiled)
      return {
        ...EMPTY_SHOWN,
        source: "decompiled",
        note,
        status: wantExpanded ? "Expanding macros" : "Decompiling",
        hasMacros,
        macros,
        lineView: wantExpanded ? "expanded" : "authored",
      };
    if ("error" in decompiled)
      return {
        ...EMPTY_SHOWN,
        source: "decompiled",
        note: `This surface could not be written as Express: ${decompiled.error}`,
        hasMacros,
        macros,
        lineView: wantExpanded ? "expanded" : "authored",
      };
    const rawExpanded = decompiledLines(decompiled.express, sent.ops).map(
      (l) => {
        const fromMacro = wantExpanded ? macroOfId(l.id, macros) : undefined;
        return fromMacro ? { ...l, macroName: fromMacro } : l;
      },
    );
    const { lines, lineOf } = numbered(rawExpanded);
    const writtenChars = written.reduce(
      (a, l) => a + (l.kind === "line" ? l.text.length : 0),
      0,
    );
    return {
      lines,
      lineOf,
      format: "express",
      writing: false,
      source: "decompiled",
      note,
      status: null,
      chars: decompiled.express.length,
      compare: wantExpanded
        ? {
            label: "authored with macros",
            chars: run?.payload?.outputChars ?? writtenChars,
          }
        : { label: "the same UI as JSON", chars: sent.jsonChars },
      hasMacros,
      macros,
      lineView: wantExpanded ? "expanded" : "authored",
    };
  }, [
    written,
    running,
    run,
    sent,
    decompiled,
    handEdited,
    wantExpanded,
    hasMacros,
    macros,
    lineView,
  ]);
}

/* ───────────────────────── line <-> component ───────────────────────── */

const HIGHLIGHT_KEY = "a2ui-component-highlight";

type Hover = { id: string; from: "line" | "surface" };
type Link = {
  hover: Hover | null;
  pinned: string | null;
  highlight: boolean;
  setHover: (h: Hover | null) => void;
  togglePin: (id: string) => void;
  toggleHighlight: () => void;
};

export const LinkContext = createContext<Link>({
  hover: null,
  pinned: null,
  highlight: true,
  setHover: () => {},
  togglePin: () => {},
  toggleHighlight: () => {},
});
export const useLink = () => useContext(LinkContext);
/** The component lit on both sides: the one under the pointer or focus, else the pinned one. */
export const activeId = (l: Pick<Link, "hover" | "pinned" | "highlight">) =>
  l.highlight ? (l.hover?.id ?? l.pinned) : null;

export function useLinkState(): Link {
  const [hover, setHoverState] = useState<Hover | null>(null);
  const [pinned, setPinned] = useState<string | null>(null);
  const [highlight, setHighlight] = useState(true);

  useEffect(() => {
    try {
      const saved = localStorage.getItem(HIGHLIGHT_KEY);
      if (saved === "false") setHighlight(false);
    } catch {}
  }, []);

  const setHover = useCallback(
    (h: Hover | null) =>
      setHoverState((cur) => {
        if (!highlight && h !== null) return null;
        return cur?.id === h?.id && cur?.from === h?.from ? cur : h;
      }),
    [highlight],
  );
  const togglePin = useCallback(
    (id: string) =>
      setPinned((p) => (!highlight ? null : p === id ? null : id)),
    [highlight],
  );
  const toggleHighlight = useCallback(() => {
    setHighlight((prev) => {
      const next = !prev;
      if (!next) {
        setHoverState(null);
        setPinned(null);
      }
      try {
        localStorage.setItem(HIGHLIGHT_KEY, String(next));
      } catch {}
      return next;
    });
  }, []);
  return useMemo(
    () => ({ hover, pinned, highlight, setHover, togglePin, toggleHighlight }),
    [hover, pinned, highlight, setHover, togglePin, toggleHighlight],
  );
}
