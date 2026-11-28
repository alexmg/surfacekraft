"use client";

import type { CSSProperties } from "react";
import { asArray } from "@/a2ui/catalog/renderers/format";

export const str = (v: unknown): string =>
  v == null || typeof v === "object" ? "" : String(v);

export const num = (v: unknown): number | undefined =>
  typeof v === "number" && Number.isFinite(v) ? v : undefined;

export const bool = (v: unknown, fallback = false): boolean =>
  typeof v === "boolean" ? v : fallback;

const RADIUS_FALLBACK: Record<string, string> = {
  "2xs": "2px",
  xs: "4px",
  sm: "6px",
  md: "8px",
  lg: "12px",
  xl: "16px",
  "2xl": "20px",
  "3xl": "24px",
  "4xl": "28px",
  full: "9999px",
};

export function resolveRadius(r: unknown): string | undefined {
  if (typeof r === "number" && Number.isFinite(r)) return `${r}px`;
  if (typeof r !== "string" || !r) return undefined;
  if (r === "full") return "9999px";
  if (r in RADIUS_FALLBACK) {
    return `var(--a2ui-radius-${r}, ${RADIUS_FALLBACK[r]})`;
  }
  return r;
}

export function resolveSpace(v: unknown): string | undefined {
  if (typeof v === "number" && Number.isFinite(v)) return `${v * 4}px`;
  if (typeof v === "string" && v) return v;
  return undefined;
}

export function resolveSize(v: unknown): string | number | undefined {
  if (typeof v === "number" && Number.isFinite(v)) return v;
  if (typeof v === "string" && v) return v;
  return undefined;
}

const SURFACE_BG: Record<string, string> = {
  surface: "var(--a2ui-color-surface, var(--a2-surface))",
  "surface-secondary":
    "var(--a2ui-color-surface-secondary, var(--a2-well, rgba(128,128,128,0.06)))",
  "surface-tertiary":
    "var(--a2ui-color-surface-tertiary, rgba(128,128,128,0.09))",
  "surface-elevated": "var(--a2ui-color-surface-elevated, var(--a2-surface))",
  "surface-soft": "var(--a2ui-color-surface-soft, rgba(128,128,128,0.04))",
  panel: "var(--a2ui-color-panel, var(--a2-surface))",
  info: "var(--a2ui-color-info, rgba(14,165,233,0.1))",
  success: "var(--a2ui-color-success, rgba(16,185,129,0.1))",
  warning: "var(--a2ui-color-warning, rgba(245,158,11,0.12))",
  caution: "var(--a2ui-color-caution, rgba(245,158,11,0.12))",
  danger: "var(--a2ui-color-danger, rgba(244,63,94,0.1))",
  discovery: "var(--a2ui-color-discovery, rgba(139,92,246,0.1))",
  "info-soft": "var(--a2ui-color-info-soft, rgba(14,165,233,0.06))",
  "success-soft": "var(--a2ui-color-success-soft, rgba(16,185,129,0.06))",
  "warning-soft": "var(--a2ui-color-warning-soft, rgba(245,158,11,0.06))",
  "danger-soft": "var(--a2ui-color-danger-soft, rgba(244,63,94,0.06))",
  "discovery-soft": "var(--a2ui-color-discovery-soft, rgba(139,92,246,0.06))",
  "info-solid": "var(--a2ui-color-info-solid, #0284c7)",
  "success-solid": "var(--a2ui-color-success-solid, #059669)",
  "warning-solid": "var(--a2ui-color-warning-solid, #d97706)",
  "danger-solid": "var(--a2ui-color-danger-solid, #e11d48)",
  "discovery-solid": "var(--a2ui-color-discovery-solid, #7c3aed)",
  accent: "var(--a2ui-color-accent, var(--a2-accent))",
};

export function resolveBackground(bg: unknown): string | undefined {
  if (typeof bg !== "string" || !bg) return undefined;
  return SURFACE_BG[bg] ?? bg;
}

const BORDER_COLOR: Record<string, string> = {
  default: "var(--a2ui-color-border-default, var(--a2-line))",
  subtle: "var(--a2ui-color-border-subtle, var(--a2-line))",
  strong: "var(--a2ui-color-border-strong, var(--a2-line-strong))",
  info: "var(--a2ui-color-border-info, rgba(14,165,233,0.35))",
  warning: "var(--a2ui-color-border-warning, rgba(245,158,11,0.4))",
  caution: "var(--a2ui-color-border-caution, rgba(245,158,11,0.4))",
  success: "var(--a2ui-color-border-success, rgba(16,185,129,0.35))",
  danger: "var(--a2ui-color-border-danger, rgba(244,63,94,0.38))",
  discovery: "var(--a2ui-color-border-discovery, rgba(139,92,246,0.35))",
};

export function resolveBorderColor(c: unknown): string {
  if (typeof c !== "string" || !c) return BORDER_COLOR.default;
  return BORDER_COLOR[c] ?? c;
}

const TEXT_COLOR: Record<string, string> = {
  default: "var(--a2ui-color-text-default, currentColor)",
  prose: "var(--a2ui-color-text-prose, currentColor)",
  primary: "var(--a2ui-color-accent, var(--a2-accent))",
  emphasis: "var(--a2ui-color-text-emphasis, var(--a2ui-color-text-default))",
  secondary: "var(--a2ui-color-text-secondary, var(--muted-foreground))",
  muted: "var(--a2ui-color-text-secondary, var(--muted-foreground))",
  tertiary: "var(--a2ui-color-text-tertiary, var(--muted-foreground))",
  success: "var(--a2ui-color-text-success, var(--a2-positive, #059669))",
  positive: "var(--a2ui-color-text-success, var(--a2-positive, #059669))",
  info: "var(--a2ui-color-text-info, var(--a2-info, #0284c7))",
  warning: "var(--a2ui-color-text-warning, var(--a2-warning, #d97706))",
  caution: "var(--a2ui-color-text-caution, var(--a2-warning, #d97706))",
  danger: "var(--a2ui-color-text-danger, var(--a2-negative, #e11d48))",
  negative: "var(--a2ui-color-text-danger, var(--a2-negative, #e11d48))",
  discovery: "var(--a2ui-color-text-discovery, var(--a2-accent, #7c3aed))",
  accent: "var(--a2ui-color-accent, var(--a2-accent, #7c3aed))",
};

export function resolveTextColor(c: unknown): string | undefined {
  if (typeof c !== "string" || !c) return undefined;
  return TEXT_COLOR[c] ?? c;
}

const ALIGN_MAP: Record<string, string> = {
  start: "flex-start",
  center: "center",
  end: "flex-end",
  baseline: "baseline",
  stretch: "stretch",
};

const JUSTIFY_MAP: Record<string, string> = {
  start: "flex-start",
  center: "center",
  end: "flex-end",
  spaceBetween: "space-between",
  spaceAround: "space-around",
  spaceEvenly: "space-evenly",
  stretch: "stretch",
};

export function containerStyle(
  props: Record<string, unknown>,
  defaults?: {
    display?: CSSProperties["display"];
    direction?: CSSProperties["flexDirection"];
    gap?: string;
    align?: string;
  },
): CSSProperties {
  const style: CSSProperties = {
    display: props.inline
      ? defaults?.display === "grid"
        ? "inline-grid"
        : "inline-flex"
      : (defaults?.display ?? "flex"),
    minWidth: 0,
  };

  if (style.display === "flex" || style.display === "inline-flex") {
    style.flexDirection =
      props.direction === "row"
        ? "row"
        : props.direction === "col" || props.direction === "column"
          ? "column"
          : (defaults?.direction ?? "column");
  }

  const align = typeof props.align === "string" ? ALIGN_MAP[props.align] ?? props.align : defaults?.align;
  if (align) style.alignItems = align;

  const justify =
    typeof props.justify === "string"
      ? JUSTIFY_MAP[props.justify] ?? props.justify
      : undefined;
  if (justify) style.justifyContent = justify;

  if (typeof props.wrap === "string") {
    style.flexWrap = props.wrap as CSSProperties["flexWrap"];
  }

  const gap = resolveSpace(props.gap);
  if (gap !== undefined) {
    style.gap = gap;
  } else if (!props.disableAutoSpacing && defaults?.gap) {
    style.gap = defaults.gap;
  }
  const rowGap = resolveSpace(props.rowGap);
  if (rowGap !== undefined) style.rowGap = rowGap;
  const columnGap = resolveSpace(props.columnGap);
  if (columnGap !== undefined) style.columnGap = columnGap;

  if (!props.flush) {
    const pad = resolveSpace(props.padding);
    if (pad !== undefined) style.padding = pad;
  } else {
    style.padding = 0;
  }

  const bg = resolveBackground(props.background);
  if (bg) style.background = bg;

  if (props.border || props.borderColor) {
    style.border = `1px solid ${resolveBorderColor(props.borderColor)}`;
  }

  const rad = resolveRadius(props.radius);
  if (rad) style.borderRadius = rad;

  const w = resolveSize(props.width);
  if (w !== undefined) style.width = w;
  const h = resolveSize(props.height);
  if (h !== undefined) style.height = h;
  const minW = resolveSize(props.minWidth ?? props.minSize);
  if (minW !== undefined) style.minWidth = minW;
  const maxW = resolveSize(props.maxWidth ?? props.maxSize);
  if (maxW !== undefined) style.maxWidth = maxW;
  const minH = resolveSize(props.minHeight ?? props.minSize);
  if (minH !== undefined) style.minHeight = minH;
  const maxH = resolveSize(props.maxHeight ?? props.maxSize);
  if (maxH !== undefined) style.maxHeight = maxH;

  if (typeof props.flex === "number") style.flex = props.flex;
  if (typeof props.weight === "number") style.flexGrow = props.weight;
  if (typeof props.aspectRatio === "string" && props.aspectRatio) {
    style.aspectRatio = props.aspectRatio;
  }
  if (props.scrollable) style.overflow = "auto";
  else if (props.clip) style.overflow = "hidden";
  if (props.shadow) {
    style.boxShadow =
      "var(--a2ui-shadow-md, 0 4px 14px rgba(15, 23, 42, 0.08))";
  }

  return style;
}

export type OptionItem = {
  value: string;
  label: string;
  description?: string;
};

export function normalizeOptions(options: unknown): OptionItem[] {
  const out: OptionItem[] = [];
  for (const item of asArray<unknown>(options)) {
    if (typeof item === "string" || typeof item === "number") {
      const s = String(item);
      out.push({ value: s, label: s });
    } else if (item && typeof item === "object") {
      const o = item as Record<string, unknown>;
      const val = str(o.value ?? o.label);
      if (!val) continue;
      out.push({
        value: val,
        label: str(o.label ?? o.value) || val,
        ...(typeof o.description === "string" && o.description
          ? { description: o.description }
          : {}),
      });
    }
  }
  return out;
}

export type ToneCheck = {
  message?: string;
  condition?:
    | boolean
    | { valid?: boolean; severity?: string; message?: string }
    | null;
};

export function evaluateChecks(checks: unknown):
  | { message: string; severity: "error" | "warning"; blocks: boolean }
  | undefined {
  if (!Array.isArray(checks)) return undefined;
  let firstWarning:
    | { message: string; severity: "error" | "warning"; blocks: boolean }
    | undefined;
  for (const item of checks as ToneCheck[]) {
    if (!item || item.condition == null) continue;
    const cond = item.condition;
    if (typeof cond === "boolean") {
      if (!cond) {
        return {
          message: item.message ?? "Invalid value",
          severity: "error",
          blocks: true,
        };
      }
    } else if (typeof cond === "object" && !cond.valid) {
      const sev: "error" | "warning" =
        cond.severity === "warning" ? "warning" : "error";
      const res = {
        message: item.message ?? cond.message ?? "Invalid value",
        severity: sev,
        blocks: sev === "error",
      };
      if (res.blocks) return res;
      firstWarning ??= res;
    }
  }
  return firstWarning;
}
