"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { Check, Copy } from "lucide-react";
import { copyText } from "@/lib/copy-text";
import type { WidgetRecord } from "@/lib/run-store";
import { cn } from "@/lib/utils";
import { focusRing } from "@/components/playground/composer";
import { highlightCode } from "@/components/start/highlight";
import { formatCss, formatHtml, formatJs } from "./format-code";

type Section = "html" | "css" | "js";

function CopyCodeButton({ text, label }: { text: string; label: string }) {
  const [copied, setCopied] = useState(false);
  const timerRef = useRef<number | null>(null);

  useEffect(() => {
    return () => {
      if (timerRef.current !== null) window.clearTimeout(timerRef.current);
    };
  }, []);

  return (
    <button
      type="button"
      onClick={() => {
        void copyText(text).then((ok) => {
          if (!ok) return;
          setCopied(true);
          if (timerRef.current !== null) window.clearTimeout(timerRef.current);
          timerRef.current = window.setTimeout(() => setCopied(false), 1600);
        });
      }}
      className={cn(
        "inline-flex h-7 items-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2 font-mono text-[11.5px] text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground",
        focusRing,
      )}
    >
      {copied ? (
        <Check className="size-3.5 text-[var(--pg-fixed)]" aria-hidden />
      ) : (
        <Copy className="size-3.5" aria-hidden />
      )}
      {copied ? "Copied" : label}
    </button>
  );
}

export function IntelligentUiCodeView({ widget }: { widget: WidgetRecord }) {
  const [section, setSection] = useState<Section>("html");
  const c = widget.content;
  const rawHtml = c.html?.join("") ?? "";
  const rawCss = c.css ?? "";
  const rawJsFunctions = c.jsFunctions ?? "";
  const rawJsExpressions = c.jsExpressions ?? [];

  const html = useMemo(() => formatHtml(rawHtml), [rawHtml]);
  const css = useMemo(() => formatCss(rawCss), [rawCss]);
  const js = useMemo(() => {
    const jsParts: string[] = [];
    if (rawJsFunctions.trim()) {
      jsParts.push("// jsFunctions\n" + formatJs(rawJsFunctions));
    }
    if (rawJsExpressions.length) {
      jsParts.push(
        "// jsExpressions\n" +
          rawJsExpressions
            .map((expr, i) => `// [${i + 1}]\n${formatJs(expr)}`)
            .join("\n\n"),
      );
    }
    return jsParts.join("\n\n");
  }, [rawJsFunctions, rawJsExpressions]);

  const rawJsLength =
    (rawJsFunctions.trim() ? rawJsFunctions.length : 0) +
    rawJsExpressions.reduce((sum, expr) => sum + expr.length, 0);

  const activeCode = section === "html" ? html : section === "css" ? css : js;
  const highlighted = useMemo(
    () => (activeCode ? highlightCode(activeCode, section) : ""),
    [activeCode, section],
  );
  const generating = c.generating !== false;

  const sections: Array<{ id: Section; label: string; count: number; done: boolean }> = [
    { id: "html", label: "HTML", count: rawHtml.length, done: Boolean(c.htmlComplete) },
    { id: "css", label: "CSS", count: rawCss.length, done: Boolean(c.cssComplete) },
    {
      id: "js",
      label: "JS",
      count: rawJsLength,
      done: Boolean(c.jsFunctionsComplete || c.jsExpressionsComplete || !generating),
    },
  ];

  const copyLabel = section === "html" ? "Copy HTML" : section === "css" ? "Copy CSS" : "Copy JS";

  return (
    <div className="flex min-h-0 flex-1 flex-col">
      <div className="flex flex-none flex-wrap items-center gap-1.5 border-b border-[var(--pg-line)] px-4 py-2">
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
        <div className="ml-auto flex items-center gap-2">
          <span className="font-mono text-[11px] text-[var(--pg-dim)]">
            {generating ? "streaming…" : "sandbox ready"}
          </span>
          {activeCode ? (
            <CopyCodeButton key={section} text={activeCode} label={copyLabel} />
          ) : null}
        </div>
      </div>
      <div className="wb-scroll min-h-0 flex-1 overflow-auto bg-[var(--pg-surface)] p-4">
        {activeCode ? (
          <pre
            data-iui-code={section}
            className="a2-code font-mono text-[12px] leading-[1.6] text-foreground"
            dangerouslySetInnerHTML={{ __html: highlighted }}
          />
        ) : (
          <p className="font-mono text-[12px] leading-relaxed text-[var(--pg-dim)]">
            {generating ? "Waiting for stream…" : `No ${section.toUpperCase()} emitted.`}
          </p>
        )}
      </div>
    </div>
  );
}
