"use client";

import type { KeyboardEvent, ReactNode } from "react";
import { cn, focusRing } from "@/lib/utils";

export type SegmentedRadioOption<T extends string> = {
  id: T;
  label: ReactNode;
  title?: string;
  dataAttr?: Record<string, string | undefined>;
};

/**
 * Shared WAI-ARIA `radiogroup` with roving `tabIndex` and `ArrowLeft`/`ArrowRight`/`Home`/`End`
 * keyboard navigation so every segmented control across the workbench follows one standard.
 */
export function SegmentedRadioGroup<T extends string>({
  label,
  value,
  options,
  onChange,
  hidden,
  className,
  optionClassName,
  activeOptionClassName,
  inactiveOptionClassName,
}: {
  label: string;
  value: T;
  options: ReadonlyArray<SegmentedRadioOption<T>>;
  onChange: (next: T) => void;
  hidden?: boolean;
  className?: string;
  optionClassName?: string;
  activeOptionClassName?: string;
  inactiveOptionClassName?: string;
}) {
  const onKeyDown = (e: KeyboardEvent<HTMLDivElement>) => {
    const idx = options.findIndex((o) => o.id === value);
    let nextIdx = -1;
    if (e.key === "ArrowRight" || e.key === "ArrowDown") {
      nextIdx = (idx + 1) % options.length;
    } else if (e.key === "ArrowLeft" || e.key === "ArrowUp") {
      nextIdx = (idx - 1 + options.length) % options.length;
    } else if (e.key === "Home") {
      nextIdx = 0;
    } else if (e.key === "End") {
      nextIdx = options.length - 1;
    } else {
      return;
    }
    e.preventDefault();
    const next = options[nextIdx];
    if (!next) return;
    onChange(next.id);
    e.currentTarget
      .querySelector<HTMLElement>(`[data-radio-id="${CSS.escape(next.id)}"]`)
      ?.focus();
  };

  return (
    <div
      hidden={hidden}
      role="radiogroup"
      aria-label={label}
      onKeyDown={onKeyDown}
      className={cn(
        "flex flex-none items-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] p-0.5",
        className,
      )}
    >
      {options.map((opt) => {
        const selected = opt.id === value;
        return (
          <button
            key={opt.id}
            type="button"
            role="radio"
            aria-checked={selected}
            tabIndex={selected ? 0 : -1}
            data-radio-id={opt.id}
            title={opt.title}
            onClick={() => onChange(opt.id)}
            {...(opt.dataAttr ?? {})}
            className={cn(
              "rounded-[4px] px-2.5 py-0.5 text-[12px] font-medium transition-colors",
              optionClassName,
              selected
                ? (activeOptionClassName ?? "bg-[var(--pg-raised)] text-foreground")
                : (inactiveOptionClassName ??
                    "text-muted-foreground hover:text-foreground"),
              focusRing,
            )}
          >
            {opt.label}
          </button>
        );
      })}
    </div>
  );
}
