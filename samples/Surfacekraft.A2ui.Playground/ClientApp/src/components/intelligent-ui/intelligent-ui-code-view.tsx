"use client";

import { useState } from "react";
import type { WidgetRecord } from "@/lib/run-store";
import { cn } from "@/lib/utils";
import { focusRing } from "@/components/playground/composer";

type Section = "html" | "css" | "js";

export function IntelligentUiCodeView({ widget }: { widget: WidgetRecord }) {
  const [section, setSection] = useState<Section>("html");
  const c = widget.content;
  const html = c.html?.join("") ?? "";
  const css = c.css ?? "";
  const jsParts: string[] = [];
  if (c.jsFunctions?.trim()) {
    jsParts.push("// jsFunctions\n" + c.jsFunctions);
  }
  if (c.jsExpressions?.length) {
    jsParts.push(
      "// jsExpressions\n" +
        c.jsExpressions.map((expr, i) => `// [${i + 1}]\n${expr}`).join("\n\n"),
    );
  }
  const js = jsParts.join("\n\n");

  const activeCode = section === "html" ? html : section === "css" ? css : js;
  const generating = c.generating !== false;

  const sections: Array<{ id: Section; label: string; count: number; done: boolean }> = [
    { id: "html", label: "HTML", count: html.length, done: Boolean(c.htmlComplete) },
    { id: "css", label: "CSS", count: css.length, done: Boolean(c.cssComplete) },
    {
      id: "js",
      label: "JS",
      count: js.length,
      done: Boolean(c.jsFunctionsComplete || c.jsExpressionsComplete || !generating),
    },
  ];

  return (
    <div className="flex min-h-0 flex-1 flex-col">
      <div className="flex flex-none items-center gap-1.5 border-b border-[var(--pg-line)] px-4 py-2">
        {sections.map((s) => (
          <button
            key={s.id}
            type="button"
            onClick={() => setSection(s.id)}
            className={cn(
              "inline-flex h-7 items-center gap-1.5 rounded-[6px] border px-2.5 font-mono text-[11.5px] transition-colors",
              section === s.id
                ? "border-[var(--pg-line-strong)] bg-[var(--pg-raised)] text-foreground"
                : "border-[var(--pg-line)] text-[var(--pg-dim)] hover:text-foreground",
              focusRing,
            )}
          >
            <span>{s.label}</span>
            <span className="text-[10.5px] tabular-nums text-[var(--pg-faint)]">
              {s.count > 0 ? `${s.count}c` : "—"}
            </span>
          </button>
        ))}
        <span className="ml-auto font-mono text-[11px] text-[var(--pg-dim)]">
          {generating ? "streaming…" : "sandbox ready"}
        </span>
      </div>
      <pre className="wb-scroll min-h-0 flex-1 overflow-auto p-4 font-mono text-[12px] leading-relaxed text-foreground/90">
        {activeCode || (
          <span className="text-[var(--pg-dim)]">
            {generating ? "Waiting for stream…" : `No ${section.toUpperCase()} emitted.`}
          </span>
        )}
      </pre>
    </div>
  );
}
