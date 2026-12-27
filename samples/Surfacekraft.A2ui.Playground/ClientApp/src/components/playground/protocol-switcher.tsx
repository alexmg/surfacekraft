"use client";

import { AppWindow, Boxes, Check, ChevronDown, Compass, Sparkles } from "lucide-react";
import { DropdownMenu } from "radix-ui";
import { RAIL_CHOICES, useMode } from "@/components/app/providers";
import type { Rail } from "@/components/app/providers";
import { cn } from "@/lib/utils";

const focusRing =
  "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--wb-violet-ring)]";

const RAIL_ICON: Record<Rail, typeof Boxes> = {
  a2ui: Boxes,
  "intelligent-ui": Sparkles,
  "mcp-apps": AppWindow,
  auto: Compass,
};

/**
 * Top-level Protocol Labs switcher (`A2UI` | `Intelligent UI` | `MCP Apps` | `Auto`) placed in the
 * landing hero and conversation header so developers can cleanly isolate and compare each protocol.
 * In compact header mode, collapses cleanly into a dropdown trigger below `@[540px]` so adjacent
 * utility controls (`MCP`, `Providers`, `New chat`) are never clipped on narrow panes or phones.
 */
export function ProtocolSwitcher({
  size = "landing",
  portal = null,
  className,
}: {
  size?: "landing" | "compact";
  portal?: HTMLElement | null;
  className?: string;
}) {
  const { rail, setRail } = useMode();
  const activeChoice =
    RAIL_CHOICES.find((r) => r.id === rail) ?? RAIL_CHOICES[0];
  const ActiveIcon = RAIL_ICON[activeChoice.id];

  const onKeyDown = (e: React.KeyboardEvent<HTMLDivElement>) => {
    const idx = RAIL_CHOICES.findIndex((r) => r.id === rail);
    let nextIdx = -1;
    if (e.key === "ArrowRight") nextIdx = (idx + 1) % RAIL_CHOICES.length;
    else if (e.key === "ArrowLeft")
      nextIdx = (idx - 1 + RAIL_CHOICES.length) % RAIL_CHOICES.length;
    else if (e.key === "Home") nextIdx = 0;
    else if (e.key === "End") nextIdx = RAIL_CHOICES.length - 1;
    else return;
    e.preventDefault();
    const next = RAIL_CHOICES[nextIdx];
    if (!next) return;
    setRail(next.id);
    e.currentTarget
      .querySelector<HTMLElement>(`[data-wb-protocol="${next.id}"]`)
      ?.focus();
  };

  return (
    <div className={cn("min-w-0", size === "compact" && "shrink", className)}>
      {size === "compact" ? (
        <DropdownMenu.Root>
          <DropdownMenu.Trigger
            aria-label={`Protocol lab: ${activeChoice.label}`}
            title={`Protocol: ${activeChoice.label} — ${activeChoice.hint}`}
            data-wb-protocol-compact
            className={cn(
              "inline-flex h-8 max-[899px]:h-11 max-w-full min-w-0 items-center gap-1.5 rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-2.5 text-[12.5px] font-medium text-foreground transition-colors hover:border-[var(--wb-violet-line)] @[540px]:hidden",
              focusRing,
            )}
          >
            <ActiveIcon
              className="size-3.5 flex-none text-[var(--wb-blue)]"
              aria-hidden
            />
            <span className="truncate">{activeChoice.shortLabel}</span>
            <ChevronDown
              className="size-3.5 flex-none opacity-60"
              aria-hidden
            />
          </DropdownMenu.Trigger>
          <DropdownMenu.Portal container={portal}>
            <DropdownMenu.Content
              side="bottom"
              align="start"
              sideOffset={6}
              className="z-50 w-[18.5rem] rounded-[10px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] p-1.5 text-foreground shadow-[0_14px_38px_-12px_var(--pg-shadow)]"
            >
              <DropdownMenu.Label className="px-2 pb-1 pt-1 text-[12px] font-medium text-[var(--pg-dim)]">
                Protocol lab
              </DropdownMenu.Label>
              <DropdownMenu.RadioGroup
                value={rail}
                onValueChange={(v) => setRail(v as Rail)}
              >
                {RAIL_CHOICES.map((r) => {
                  const Icon = RAIL_ICON[r.id];
                  const selected = rail === r.id;
                  return (
                    <DropdownMenu.RadioItem
                      key={r.id}
                      value={r.id}
                      data-wb-protocol-item={r.id}
                      className="flex cursor-pointer select-none items-start gap-2.5 rounded-[6px] px-2.5 py-2 text-[13px] outline-none data-[highlighted]:bg-[var(--pg-raised)]"
                    >
                      <Icon
                        className={cn(
                          "mt-0.5 size-4 flex-none",
                          selected
                            ? "text-[var(--wb-blue)]"
                            : "text-[var(--pg-dim)]",
                        )}
                        aria-hidden
                      />
                      <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                        <span className="font-medium leading-snug text-foreground">
                          {r.label}
                        </span>
                        <span className="text-[11.5px] leading-snug text-[var(--pg-dim)]">
                          {r.hint}
                        </span>
                      </span>
                      <span className="mt-0.5 flex size-4 flex-none items-center justify-center">
                        <DropdownMenu.ItemIndicator>
                          <Check className="size-3.5 text-[var(--wb-blue)]" aria-hidden />
                        </DropdownMenu.ItemIndicator>
                      </span>
                    </DropdownMenu.RadioItem>
                  );
                })}
              </DropdownMenu.RadioGroup>
            </DropdownMenu.Content>
          </DropdownMenu.Portal>
        </DropdownMenu.Root>
      ) : null}

      <div
        role="radiogroup"
        aria-label="Protocol lab"
        data-wb-protocol-switcher
        onKeyDown={onKeyDown}
        className={cn(
          "max-w-full items-center overflow-x-auto rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-surface)] [scrollbar-width:none]",
          size === "landing"
            ? "inline-flex flex-none gap-1 p-1 shadow-[0_6px_20px_-14px_var(--pg-shadow)]"
            : "hidden min-w-0 shrink gap-0.5 p-0.5 @[540px]:inline-flex",
        )}
      >
        {RAIL_CHOICES.map((r) => {
          const selected = rail === r.id;
          const Icon = RAIL_ICON[r.id];
          return (
            <button
              key={r.id}
              type="button"
              role="radio"
              aria-checked={selected}
              tabIndex={selected ? 0 : -1}
              data-wb-protocol={r.id}
              title={r.hint}
              onClick={() => setRail(r.id)}
              className={cn(
                "inline-flex items-center gap-1.5 rounded-[4px] border font-medium whitespace-nowrap transition-[background-color,color,border-color,box-shadow]",
                size === "landing"
                  ? "h-8 max-[899px]:h-11 px-3 text-[13px] max-[480px]:px-2.5 max-[480px]:text-[12px]"
                  : "h-7 max-[899px]:h-11 px-2 text-[12px]",
                selected
                  ? "border-[var(--pg-line)] bg-[var(--pg-panel)] text-foreground shadow-[0_1px_3px_-1px_var(--pg-shadow)] dark:border-[var(--pg-line-strong)] dark:bg-[var(--pg-raised)]"
                  : "border-transparent text-[var(--pg-dim)] hover:text-foreground",
                focusRing,
              )}
            >
              <Icon
                className={cn(
                  size === "landing" ? "size-3.5" : "size-3",
                  selected ? "text-[var(--wb-blue)]" : "opacity-75",
                )}
                aria-hidden
              />
              <span>{r.shortLabel}</span>
            </button>
          );
        })}
      </div>
    </div>
  );
}
