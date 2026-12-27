"use client";

import { useMemo, useState } from "react";
import type { KeyboardEvent } from "react";
import { Check, Copy } from "lucide-react";
import { CATALOG_ID } from "@/a2ui/catalog/ids";
import { sampleFor, sampleOps } from "@/a2ui/catalog/samples";
import { JsonView } from "@/components/app/json-view";
import {
  useViewportState,
  ViewportControls,
  ViewportFrame,
} from "@/components/playground/viewport-frame";
import { cn, focusRing } from "@/lib/utils";
import { StagePreview } from "./live-preview";

export type Code = { file: string; html: string | null; raw: string | null };

const TABS = [
  { id: "preview", label: "Preview" },
  { id: "express", label: "Express" },
  { id: "json", label: "A2UI JSON" },
  { id: "definition", label: "Definition" },
  { id: "renderer", label: "Renderer" },
] as const;
type TabId = (typeof TABS)[number]["id"];

/**
 * Preview, the sample as Express and as A2UI JSON, and (for the playground's
 * own components) the Zod definition and the React renderer. Express is the
 * same sample decompiled on the server by `toExpress`.
 */
export function ComponentTabs({
  name,
  intrinsic,
  wide,
  catalogId = CATALOG_ID,
  express,
  definition,
  renderer,
}: {
  name: string;
  intrinsic: boolean;
  wide: boolean;
  catalogId?: string;
  express: Code;
  definition?: Code;
  renderer?: Code;
}) {
  const [tab, setTab] = useState<TabId>("preview");
  const viewport = useViewportState(null);
  const ops = useMemo(() => {
    const s = sampleFor(name);
    return s ? sampleOps(name, s, catalogId) : [];
  }, [name, catalogId]);
  const json = useMemo(() => JSON.stringify(ops, null, 2), [ops]);
  const tabs = TABS.filter((t) =>
    t.id === "definition"
      ? !!definition
      : t.id === "renderer"
        ? !!renderer
        : true,
  );
  const code =
    tab === "express"
      ? express
      : tab === "definition"
        ? definition
        : tab === "renderer"
          ? renderer
          : undefined;

  const copyText = tab === "json" ? json : (code?.raw ?? null);
  const file =
    tab === "json"
      ? `${ops.length} ${ops.length === 1 ? "operation" : "operations"}, A2UI 1.0`
      : (code?.file ?? null);

  const onTabKeyDown = (e: KeyboardEvent<HTMLDivElement>) => {
    const idx = tabs.findIndex((t) => t.id === tab);
    let nextIdx = -1;
    if (e.key === "ArrowRight") nextIdx = (idx + 1) % tabs.length;
    else if (e.key === "ArrowLeft")
      nextIdx = (idx - 1 + tabs.length) % tabs.length;
    else if (e.key === "Home") nextIdx = 0;
    else if (e.key === "End") nextIdx = tabs.length - 1;
    else return;
    e.preventDefault();
    const next = tabs[nextIdx];
    if (!next) return;
    setTab(next.id);
    e.currentTarget
      .querySelector<HTMLElement>(`[data-comp-tab="${next.id}"]`)
      ?.focus();
  };

  return (
    <div>
      <div className="flex h-10 items-center justify-between gap-4 border-b border-border">
        <div
          role="tablist"
          aria-label="Component views"
          onKeyDown={onTabKeyDown}
          className="-mb-px flex h-full min-w-0 items-stretch gap-5 overflow-x-auto [scrollbar-width:none]"
        >
          {tabs.map((t) => {
            const active = tab === t.id;
            return (
              <button
                key={t.id}
                id={`comp-tab-${t.id}`}
                type="button"
                role="tab"
                data-comp-tab={t.id}
                aria-selected={active}
                aria-controls={`comp-panel-${t.id}`}
                tabIndex={active ? 0 : -1}
                onClick={() => setTab(t.id)}
                className={cn(
                  "flex-none whitespace-nowrap border-b-2 text-[13.5px] font-medium transition-colors",
                  active
                    ? "border-[#0369a1] text-foreground dark:border-[#38bdf8]"
                    : "border-transparent text-muted-foreground hover:text-foreground",
                  focusRing,
                )}
              >
                {t.label}
              </button>
            );
          })}
        </div>
        {tab === "preview" ? (
          <ViewportControls
            width={viewport.width}
            availWidth={viewport.availWidth}
            onChange={viewport.setWidth}
            compact
          />
        ) : file ? (
          <span className="hidden truncate font-mono text-[11.5px] text-muted-foreground/80 sm:block">
            {file}
          </span>
        ) : null}
      </div>

      <div
        id={`comp-panel-${tab}`}
        role="tabpanel"
        aria-labelledby={`comp-tab-${tab}`}
        className="mt-4"
      >
        {tab === "preview" ? (
          <div
            data-preview={name}
            className="docs-stage flex min-h-[360px] items-center justify-center rounded-[10px] border border-border px-6 py-12 sm:px-10"
          >
            <ViewportFrame
              width={viewport.width}
              onWidthChange={viewport.setWidth}
              onAvailWidthChange={viewport.setAvailWidth}
              className="flex justify-center"
            >
              <div className="flex w-full justify-center">
                <StagePreview
                  name={name}
                  intrinsic={intrinsic}
                  wide={wide}
                  catalogId={catalogId}
                />
              </div>
            </ViewportFrame>
          </div>
        ) : (
          <div className="relative overflow-hidden rounded-[10px] border border-border bg-[#f1f5f9] dark:bg-[#080b10]">
            {copyText ? <CopyButton text={copyText} /> : null}
            <div className="docs-scroll max-h-[560px] overflow-auto p-5 pr-14">
              {tab === "json" ? (
                <JsonView value={ops} />
              ) : code ? (
                <CodePane
                  code={code}
                  missing={
                    tab === "express"
                      ? "This sample does not decompile to Express."
                      : undefined
                  }
                />
              ) : null}
            </div>
          </div>
        )}
      </div>
    </div>
  );
}

function CodePane({ code, missing }: { code: Code; missing?: string }) {
  if (!code.html) {
    return (
      <p className="text-[13px] text-muted-foreground">
        {missing ?? (
          <>
            Could not extract this entry. See{" "}
            <span className="font-mono text-foreground">{code.file}</span>.
          </>
        )}
      </p>
    );
  }
  return (
    <pre
      className="docs-code"
      dangerouslySetInnerHTML={{ __html: code.html }}
    />
  );
}

function CopyButton({ text }: { text: string }) {
  const [done, setDone] = useState(false);
  return (
    <button
      type="button"
      aria-label="Copy code"
      onClick={() => {
        void navigator.clipboard?.writeText(text).then(() => {
          setDone(true);
          setTimeout(() => setDone(false), 1400);
        });
      }}
      className={cn(
        "absolute right-3 top-3 z-10 flex size-7 items-center justify-center rounded-[6px] border border-border bg-card text-muted-foreground transition-colors hover:border-[#4338ca] hover:text-foreground dark:hover:border-[#6366f1]",
        focusRing,
      )}
    >
      {done ? (
        <Check className="size-3.5 text-[#047857] dark:text-[#34d399]" />
      ) : (
        <Copy className="size-3.5" />
      )}
    </button>
  );
}
