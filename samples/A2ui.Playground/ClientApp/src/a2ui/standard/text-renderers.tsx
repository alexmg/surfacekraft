"use client";

import { createContext, useContext, useEffect, useMemo, useRef, useState } from "react";
import type { CSSProperties, ReactNode } from "react";
import ReactMarkdown from "react-markdown";
import remarkGfm from "remark-gfm";
import { highlight as highlightCode } from "sugar-high";
import { Check, Copy } from "lucide-react";
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/components/ui/dialog";
import {
  Popover as PopoverRoot,
  PopoverContent as PopoverContentPrimitive,
  PopoverTrigger as PopoverTriggerPrimitive,
} from "@/components/ui/popover";
import {
  Tooltip as TooltipRoot,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from "@/components/ui/tooltip";
import { useA2uiAccessibility } from "@/lib/a2ui-engine";
import {
  num,
  resolveSize,
  resolveSpace,
  resolveTextColor,
  str,
} from "./style-utils";

type P = Record<string, unknown>;

const TEXT_SIZE: Record<string, string> = {
  "3xs": "10px",
  "2xs": "11px",
  xs: "11.5px",
  sm: "12.5px",
  md: "13.5px",
  lg: "15.5px",
  xl: "18px",
  "2xl": "22px",
  "3xl": "26px",
};

const TITLE_SIZE: Record<string, string> = {
  sm: "14px",
  md: "16px",
  lg: "19px",
  xl: "22px",
  "2xl": "26px",
  "3xl": "30px",
};

const FONT_WEIGHT: Record<string, number> = {
  normal: 400,
  medium: 500,
  semibold: 600,
  bold: 700,
};

function lineClampStyle(maxLines: unknown): CSSProperties {
  if (typeof maxLines !== "number" || maxLines <= 0) return {};
  return {
    display: "-webkit-box",
    WebkitBoxOrient: "vertical",
    WebkitLineClamp: maxLines,
    overflow: "hidden",
  };
}

function TitleComponent(p: P) {
  const aria = useA2uiAccessibility();
  const sizeKey = str(p.size) || "lg";
  const fontSize = TITLE_SIZE[sizeKey] ?? sizeKey;
  return (
    <h3
      {...aria}
      className="m-0 tracking-tight"
      style={{
        fontSize,
        fontWeight: FONT_WEIGHT[str(p.fontWeight)] ?? (p.strong === false ? 500 : 600),
        color: resolveTextColor(p.color) ?? "var(--a2ui-color-text-default, currentColor)",
        textAlign: (typeof p.textAlign === "string" ? p.textAlign : undefined) as CSSProperties["textAlign"],
        fontStyle: p.italic ? "italic" : undefined,
        fontVariantNumeric: p.tabularNums ? "tabular-nums" : undefined,
        width: resolveSize(p.width),
        overflow: p.truncate ? "hidden" : undefined,
        textOverflow: p.truncate ? "ellipsis" : undefined,
        whiteSpace: p.truncate ? "nowrap" : undefined,
        lineHeight: 1.25,
        ...lineClampStyle(p.maxLines),
      }}
    >
      {str(p.text)}
    </h3>
  );
}

function TextComponent(p: P) {
  const aria = useA2uiAccessibility();
  const rawText = str(p.text);
  const sizeKey = str(p.size) || "md";
  const fontSize =
    resolveSize(p.fontSize) ?? TEXT_SIZE[sizeKey] ?? "13.5px";
  const hasInlineFormatting =
    !p.preserveWhitespace &&
    rawText.length > 0 &&
    /[*_`[\]]/.test(rawText);

  const style: CSSProperties = {
    fontSize,
    fontWeight: FONT_WEIGHT[str(p.fontWeight)] ?? (p.strong ? 600 : undefined),
    color: resolveTextColor(p.color) ?? "var(--a2ui-color-text-prose, var(--a2ui-color-text-default, currentColor))",
    textAlign: (typeof p.textAlign === "string" ? p.textAlign : undefined) as CSSProperties["textAlign"],
    fontStyle: p.italic ? "italic" : undefined,
    fontVariantNumeric: p.tabularNums ? "tabular-nums" : undefined,
    width: resolveSize(p.width),
    flexGrow: typeof p.weight === "number" ? p.weight : undefined,
    lineHeight: p.lineHeight as CSSProperties["lineHeight"] ?? 1.55,
    textDecoration:
      [p.underline && "underline", p.lineThrough && "line-through"]
        .filter(Boolean)
        .join(" ") || undefined,
    overflow: p.truncate ? "hidden" : undefined,
    textOverflow: p.truncate ? "ellipsis" : undefined,
    whiteSpace: p.truncate
      ? "nowrap"
      : p.preserveWhitespace
        ? "pre-wrap"
        : undefined,
    ...lineClampStyle(p.maxLines),
  };

  if (p.children && !rawText) {
    const Tag = p.inline ? "span" : "div";
    return (
      <Tag {...aria} style={style}>
        {p.children as ReactNode}
      </Tag>
    );
  }

  if (hasInlineFormatting && !p.inline) {
    return (
      <div {...aria} className="a2-md [&>p]:m-0" style={style}>
        <ReactMarkdown remarkPlugins={[remarkGfm]}>{rawText}</ReactMarkdown>
      </div>
    );
  }

  const Tag = p.inline ? "span" : "p";
  return (
    <Tag {...aria} className="m-0" style={style}>
      {rawText}
    </Tag>
  );
}

function CaptionComponent(p: P) {
  const aria = useA2uiAccessibility();
  const sizeKey = str(p.size) || "xs";
  return (
    <p
      {...aria}
      className="m-0 leading-snug"
      style={{
        fontSize: TEXT_SIZE[sizeKey] ?? "12px",
        fontWeight: FONT_WEIGHT[str(p.fontWeight)],
        color:
          resolveTextColor(p.color) ??
          "var(--a2ui-color-text-secondary, var(--muted-foreground))",
        textAlign: (typeof p.textAlign === "string" ? p.textAlign : undefined) as CSSProperties["textAlign"],
        overflow: p.truncate ? "hidden" : undefined,
        textOverflow: p.truncate ? "ellipsis" : undefined,
        whiteSpace: p.truncate ? "nowrap" : undefined,
        ...lineClampStyle(p.maxLines),
      }}
    >
      {str(p.text)}
    </p>
  );
}

function LabelComponent(p: P) {
  const aria = useA2uiAccessibility();
  const sizeKey = str(p.size) || "sm";
  return (
    <label
      {...aria}
      htmlFor={typeof p.htmlFor === "string" ? p.htmlFor : undefined}
      style={{
        fontSize: TEXT_SIZE[sizeKey] ?? "12.5px",
        fontWeight: FONT_WEIGHT[str(p.fontWeight)] ?? 500,
        color:
          resolveTextColor(p.color) ??
          "var(--a2ui-color-text-default, currentColor)",
        textAlign: (typeof p.textAlign === "string" ? p.textAlign : undefined) as CSSProperties["textAlign"],
        width: resolveSize(p.width),
        overflow: p.truncate ? "hidden" : undefined,
        textOverflow: p.truncate ? "ellipsis" : undefined,
        whiteSpace: p.truncate ? "nowrap" : undefined,
      }}
    >
      {str(p.text)}
    </label>
  );
}

function BoldComponent(p: P) {
  const aria = useA2uiAccessibility();
  return (
    <strong
      {...aria}
      style={{ fontWeight: FONT_WEIGHT[str(p.fontWeight)] ?? 600 }}
    >
      {str(p.text)}
    </strong>
  );
}

function ItalicComponent(p: P) {
  const aria = useA2uiAccessibility();
  return <em {...aria}>{str(p.text)}</em>;
}

function UnderlineComponent(p: P) {
  const aria = useA2uiAccessibility();
  return <u {...aria}>{str(p.text)}</u>;
}

function StrikethroughComponent(p: P) {
  const aria = useA2uiAccessibility();
  return <s {...aria}>{str(p.text)}</s>;
}

const BADGE_COLORS: Record<
  string,
  { bg: string; fg: string; border: string; solidBg: string; solidFg: string }
> = {
  secondary: {
    bg: "var(--a2ui-color-badge-secondary, rgba(128,128,128,0.12))",
    fg: "var(--a2ui-color-text-default, currentColor)",
    border: "var(--a2ui-color-border-default, var(--a2-line))",
    solidBg: "var(--a2ui-color-surface-inverted, #27272a)",
    solidFg: "var(--a2ui-color-on-accent, #fff)",
  },
  success: {
    bg: "var(--a2ui-color-success, rgba(16,185,129,0.12))",
    fg: "var(--a2ui-color-text-success, #059669)",
    border: "var(--a2ui-color-border-success, rgba(16,185,129,0.3))",
    solidBg: "var(--a2ui-color-success-solid, #059669)",
    solidFg: "#fff",
  },
  warning: {
    bg: "var(--a2ui-color-warning, rgba(245,158,11,0.14))",
    fg: "var(--a2ui-color-text-warning, #b45309)",
    border: "var(--a2ui-color-border-warning, rgba(245,158,11,0.35))",
    solidBg: "var(--a2ui-color-warning-solid, #d97706)",
    solidFg: "#fff",
  },
  danger: {
    bg: "var(--a2ui-color-danger, rgba(244,63,94,0.12))",
    fg: "var(--a2ui-color-text-danger, #e11d48)",
    border: "var(--a2ui-color-border-danger, rgba(244,63,94,0.32))",
    solidBg: "var(--a2ui-color-danger-solid, #e11d48)",
    solidFg: "#fff",
  },
  info: {
    bg: "var(--a2ui-color-info, rgba(14,165,233,0.12))",
    fg: "var(--a2ui-color-text-info, #0284c7)",
    border: "var(--a2ui-color-border-info, rgba(14,165,233,0.3))",
    solidBg: "var(--a2ui-color-info-solid, #0284c7)",
    solidFg: "#fff",
  },
  discovery: {
    bg: "var(--a2ui-color-discovery, rgba(139,92,246,0.12))",
    fg: "var(--a2ui-color-text-discovery, #7c3aed)",
    border: "var(--a2ui-color-border-discovery, rgba(139,92,246,0.3))",
    solidBg: "var(--a2ui-color-discovery-solid, #7c3aed)",
    solidFg: "#fff",
  },
};

function BadgeComponent(p: P) {
  const aria = useA2uiAccessibility();
  const tone = BADGE_COLORS[str(p.color)] ?? BADGE_COLORS.secondary;
  const variant = str(p.variant) || "soft";
  const size = str(p.size) || "md";
  const pill = p.pill !== false;

  const style: CSSProperties = {
    display: "inline-flex",
    alignItems: "center",
    maxWidth: resolveSize(p.maxWidth),
    padding:
      resolveSpace(p.padding) ??
      (size === "sm" ? "2px 7px" : size === "lg" ? "4px 10px" : "2px 8px"),
    fontSize: size === "sm" ? "11px" : size === "lg" ? "12.5px" : "11.5px",
    fontWeight: FONT_WEIGHT[str(p.fontWeight)] ?? 500,
    borderRadius: pill ? "9999px" : "var(--a2ui-radius-xs, 6px)",
    border: `1px solid ${variant === "solid" ? "transparent" : tone.border}`,
    background:
      variant === "solid"
        ? tone.solidBg
        : variant === "outline"
          ? "transparent"
          : tone.bg,
    color: variant === "solid" ? tone.solidFg : tone.fg,
    lineHeight: 1.35,
    whiteSpace: "nowrap",
  };

  return (
    <span {...aria} style={style}>
      {str(p.label)}
    </span>
  );
}

function BlockquoteComponent(p: P) {
  const aria = useA2uiAccessibility();
  return (
    <blockquote
      {...aria}
      className="a2-md my-1 border-l-2 pl-3.5 text-[13.5px] leading-relaxed [&>p]:m-0"
      style={{
        borderColor: "var(--a2ui-color-accent, var(--a2-accent))",
        color: "var(--a2ui-color-text-secondary, var(--muted-foreground))",
      }}
    >
      <ReactMarkdown remarkPlugins={[remarkGfm]}>{str(p.text)}</ReactMarkdown>
    </blockquote>
  );
}

function CodeComponent(p: P) {
  const aria = useA2uiAccessibility();
  const [copied, setCopied] = useState(false);
  const code = str(p.text);
  const lang = str(p.language);
  const html = useMemo(() => highlightCode(code), [code]);

  return (
    <div
      {...aria}
      className="w-full min-w-0 overflow-hidden border"
      style={{
        borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
        borderRadius: "var(--a2ui-radius-md, 10px)",
        background: "var(--a2ui-color-surface-secondary, var(--a2-well))",
      }}
    >
      <div
        className="flex items-center justify-between border-b px-3 py-1.5 font-mono text-[11px]"
        style={{
          borderColor: "var(--a2ui-color-border-subtle, var(--a2-line))",
          color: "var(--a2ui-color-text-secondary, var(--muted-foreground))",
        }}
      >
        <span>{lang || "code"}</span>
        <button
          type="button"
          onClick={() => {
            void navigator.clipboard?.writeText(code);
            setCopied(true);
            setTimeout(() => setCopied(false), 1200);
          }}
          className="inline-flex items-center gap-1 rounded px-1.5 py-0.5 transition hover:opacity-80"
        >
          {copied ? <Check className="size-3" /> : <Copy className="size-3" />}
          {copied ? "Copied" : "Copy"}
        </button>
      </div>
      <pre className="a2-code m-0 overflow-x-auto px-3.5 py-2.5 font-mono text-[12.5px] leading-[1.6]">
        <code dangerouslySetInnerHTML={{ __html: html }} />
      </pre>
    </div>
  );
}

function MarkdownComponent(p: P) {
  const aria = useA2uiAccessibility();
  return (
    <div
      {...aria}
      className="a2-md min-w-0 text-[13.5px] leading-relaxed"
      style={{ color: "var(--a2ui-color-text-prose, var(--a2ui-color-text-default, currentColor))" }}
    >
      <ReactMarkdown remarkPlugins={[remarkGfm]}>{str(p.text)}</ReactMarkdown>
    </div>
  );
}

function prettifyTex(tex: string): string {
  return tex
    .replace(/\\bar\{([^}]+)\}/g, "$1\u0304")
    .replace(/\\sum_\{([^}]+)\}\^\{([^}]+)\}/g, "∑($1 → $2)")
    .replace(/\\sum/g, "∑")
    .replace(/\\prod/g, "∏")
    .replace(/\\int/g, "∫")
    .replace(/\\frac\{([^}]+)\}\{([^}]+)\}/g, "($1) / ($2)")
    .replace(/\\sqrt\{([^}]+)\}/g, "√($1)")
    .replace(/\\times/g, "×")
    .replace(/\\cdot/g, "·")
    .replace(/\\pm/g, "±")
    .replace(/\\leq/g, "≤")
    .replace(/\\geq/g, "≥")
    .replace(/\\neq/g, "≠")
    .replace(/\\approx/g, "≈")
    .replace(/\\infty/g, "∞")
    .replace(/\\alpha/g, "α")
    .replace(/\\beta/g, "β")
    .replace(/\\gamma/g, "γ")
    .replace(/\\theta/g, "θ")
    .replace(/\\lambda/g, "λ")
    .replace(/\\mu/g, "μ")
    .replace(/\\pi/g, "π")
    .replace(/\\sigma/g, "σ")
    .replace(/\\Delta/g, "Δ")
    .replace(/\\to|\\rightarrow/g, "→")
    .replace(/\\left|\\right/g, "")
    .replace(/\{([^}]*)\}/g, "$1");
}

function MathComponent(p: P) {
  const aria = useA2uiAccessibility();
  const formatted = prettifyTex(str(p.value));
  if (p.block) {
    return (
      <div
        {...aria}
        className="w-full overflow-x-auto border px-4 py-3 text-center font-mono text-[14px]"
        style={{
          borderColor: "var(--a2ui-color-border-subtle, var(--a2-line))",
          borderRadius: "var(--a2ui-radius-md, 10px)",
          background: "var(--a2ui-color-surface-soft, rgba(128,128,128,0.04))",
          color: "var(--a2ui-color-text-default, currentColor)",
        }}
      >
        {formatted}
      </div>
    );
  }
  return (
    <span {...aria} className="font-mono text-[0.95em]">
      {formatted}
    </span>
  );
}

function ShimmerTextComponent(p: P) {
  const aria = useA2uiAccessibility();
  const sizeKey = str(p.size) || "md";
  return (
    <span
      {...aria}
      className="animate-pulse font-medium"
      style={{
        fontSize: TEXT_SIZE[sizeKey] ?? "13.5px",
        fontWeight: FONT_WEIGHT[str(p.fontWeight)],
        color:
          resolveTextColor(p.color) ??
          "var(--a2ui-color-text-secondary, var(--muted-foreground))",
        fontStyle: p.italic ? "italic" : undefined,
        textDecoration: p.lineThrough ? "line-through" : undefined,
        width: resolveSize(p.width),
      }}
    >
      {str(p.text)}
    </span>
  );
}

function LinkComponent(p: P) {
  const aria = useA2uiAccessibility();
  const href = str(p.href);
  const safeHref = /^(https?:|mailto:|\/)/i.test(href) ? href : undefined;
  return (
    <a
      {...aria}
      href={safeHref}
      title={typeof p.title === "string" ? p.title : undefined}
      target={safeHref?.startsWith("http") ? "_blank" : undefined}
      rel={safeHref?.startsWith("http") ? "noopener noreferrer" : undefined}
      className="inline underline underline-offset-4 transition-opacity hover:opacity-80"
      style={{
        color: "var(--a2ui-color-accent, var(--a2-accent))",
      }}
    >
      {str(p.text) || href}
    </a>
  );
}

function TooltipComponent(p: P) {
  const aria = useA2uiAccessibility();
  return (
    <TooltipProvider>
      <TooltipRoot>
        <TooltipTrigger asChild>
          <span {...aria} className="inline-flex cursor-help items-center">
            {p.trigger as ReactNode}
          </span>
        </TooltipTrigger>
        <TooltipContent>{p.content as ReactNode}</TooltipContent>
      </TooltipRoot>
    </TooltipProvider>
  );
}

function PulseIndicatorComponent(p: P) {
  const aria = useA2uiAccessibility();
  const size = num(p.size) ?? 10;
  const color =
    resolveTextColor(p.color ?? p.pulseColor) ??
    "var(--a2ui-color-text-success, var(--a2-positive, #10b981))";
  return (
    <span
      {...aria}
      aria-label={str(p.label) || "Active indicator"}
      className="relative inline-flex shrink-0 items-center justify-center"
      style={{ width: size, height: size }}
    >
      <span
        className="absolute inset-0 animate-ping rounded-full opacity-60"
        style={{ background: color }}
      />
      <span
        className="relative rounded-full"
        style={{ width: size, height: size, background: color }}
      />
    </span>
  );
}

function FlashcardFlipComponent(p: P) {
  const aria = useA2uiAccessibility();
  const [flipped, setFlipped] = useState(false);
  return (
    <button
      {...aria}
      type="button"
      onClick={() => setFlipped((f) => !f)}
      className="flex w-full min-w-0 flex-col items-start gap-2 border p-4 text-left transition hover:opacity-95"
      style={{
        borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
        borderRadius: "var(--a2ui-radius-lg, 14px)",
        background: flipped
          ? "var(--a2ui-color-surface-secondary, var(--a2-well))"
          : "var(--a2ui-color-surface, var(--a2-surface))",
      }}
    >
      <span
        className="text-[11px] font-medium uppercase tracking-wider"
        style={{ color: "var(--a2ui-color-text-secondary, var(--muted-foreground))" }}
      >
        {flipped ? "Answer" : str(p.hint) || "Question"}
      </span>
      <span
        className="text-[14px] font-medium leading-relaxed"
        style={{ color: "var(--a2ui-color-text-default, currentColor)" }}
      >
        {flipped ? str(p.back) : str(p.front)}
      </span>
    </button>
  );
}

type PopoverCtxValue = {
  open: boolean;
  setOpen: (v: boolean) => void;
  showOnHover: boolean;
  hoverDelay: number;
};

const PopoverContext = createContext<PopoverCtxValue | null>(null);

function PopoverComponent(p: P) {
  const controlled = typeof p.open === "boolean" ? p.open : undefined;
  const [localOpen, setLocalOpen] = useState(controlled ?? false);
  const open = controlled ?? localOpen;
  const setOpen = (next: boolean) => {
    setLocalOpen(next);
    if (typeof p.setOpen === "function") (p.setOpen as (v: boolean) => void)(next);
  };
  const showOnHover = Boolean(p.showOnHover);
  const hoverDelay = num(p.hoverOpenDelay) ?? 0;

  return (
    <PopoverContext.Provider value={{ open, setOpen, showOnHover, hoverDelay }}>
      <PopoverRoot open={open} onOpenChange={setOpen}>
        {p.children as ReactNode}
      </PopoverRoot>
    </PopoverContext.Provider>
  );
}

function PopoverTriggerComponent(p: P) {
  const ctx = useContext(PopoverContext);
  const timerRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  useEffect(
    () => () => {
      if (timerRef.current) clearTimeout(timerRef.current);
    },
    [],
  );

  return (
    <PopoverTriggerPrimitive asChild>
      <span
        className={p.block ? "block w-full cursor-pointer" : "inline-flex cursor-pointer"}
        onMouseEnter={
          ctx?.showOnHover
            ? () => {
                if (timerRef.current) clearTimeout(timerRef.current);
                timerRef.current = setTimeout(() => ctx.setOpen(true), ctx.hoverDelay);
              }
            : undefined
        }
        onMouseLeave={
          ctx?.showOnHover
            ? () => {
                if (timerRef.current) clearTimeout(timerRef.current);
                ctx.setOpen(false);
              }
            : undefined
        }
      >
        {p.children as ReactNode}
      </span>
    </PopoverTriggerPrimitive>
  );
}

function PopoverContentComponent(p: P) {
  const side = (["top", "right", "bottom", "left"].includes(str(p.side))
    ? str(p.side)
    : "bottom") as "top" | "right" | "bottom" | "left";
  const align = (["start", "center", "end"].includes(str(p.align))
    ? str(p.align)
    : "center") as "start" | "center" | "end";
  return (
    <PopoverContentPrimitive
      side={side}
      align={align}
      sideOffset={num(p.sideOffset) ?? 6}
      style={{ width: resolveSize(p.width) }}
      className="text-[13px]"
    >
      {p.children as ReactNode}
    </PopoverContentPrimitive>
  );
}

function ModalComponent(p: P) {
  const controlled = typeof p.open === "boolean" ? p.open : undefined;
  const [localOpen, setLocalOpen] = useState(controlled ?? false);
  const open = controlled ?? localOpen;
  const setOpen = (next: boolean) => {
    setLocalOpen(next);
    if (typeof p.setOpen === "function") (p.setOpen as (v: boolean) => void)(next);
  };
  return (
    <Dialog open={open} onOpenChange={setOpen}>
      {p.trigger ? (
        <DialogTrigger asChild>
          <span className="inline-flex">{p.trigger as ReactNode}</span>
        </DialogTrigger>
      ) : null}
      <DialogContent
        style={{
          maxWidth: resolveSize(p.maxWidth) ?? 480,
          background: "var(--a2ui-color-surface, var(--background))",
          color: "var(--a2ui-color-text-default, var(--foreground))",
        }}
      >
        {p.title ? (
          <DialogHeader>
            <DialogTitle>{str(p.title)}</DialogTitle>
          </DialogHeader>
        ) : null}
        <div className="min-w-0 text-[13.5px] leading-relaxed">
          {p.content as ReactNode}
        </div>
      </DialogContent>
    </Dialog>
  );
}

export const textStandardRenderers = {
  Title: TitleComponent,
  Text: TextComponent,
  Caption: CaptionComponent,
  Label: LabelComponent,
  Bold: BoldComponent,
  Italic: ItalicComponent,
  Underline: UnderlineComponent,
  Strikethrough: StrikethroughComponent,
  Badge: BadgeComponent,
  Blockquote: BlockquoteComponent,
  Code: CodeComponent,
  Markdown: MarkdownComponent,
  Math: MathComponent,
  ShimmerText: ShimmerTextComponent,
  Link: LinkComponent,
  Tooltip: TooltipComponent,
  PulseIndicator: PulseIndicatorComponent,
  FlashcardFlip: FlashcardFlipComponent,
  Popover: PopoverComponent,
  PopoverTrigger: PopoverTriggerComponent,
  PopoverContent: PopoverContentComponent,
  Modal: ModalComponent,
};
