"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useState } from "react";
import { Dialog as DialogPrimitive } from "radix-ui";
import {
  BookOpen,
  ChevronDown,
  LayoutGrid,
  MessagesSquare,
  Menu,
  Moon,
  Play,
  Search,
  Sun,
  X,
} from "lucide-react";
import type { LucideIcon } from "lucide-react";
import "@/app/site.css";
import { setTheme, useTheme } from "@/lib/theme";
import { cn, focusRing } from "@/lib/utils";
import { SOURCE_URL } from "@/components/start/links";
import { SurfacekraftMark } from "./brand";
import { CODE_ANALYZER_NAMES, GROUPS } from "@/components/docs/catalog-index";
import { useStandardNames } from "@/components/docs/use-standard-names";

type Active = "playground" | "build" | "components" | "start";
/** `icon`: shown beside the label in the menu sheet only. */
type Item = { id: Active; label: string; href: string; icon: LucideIcon };

/** The workbench is the home page, then the way into your own app, then the component catalog. */
const NAV: Item[] = [
  { id: "playground", label: "Playground", href: "/", icon: MessagesSquare },
  { id: "build", label: "Watch", href: "/watch", icon: Play },
  { id: "start", label: "Get started", href: "/start", icon: BookOpen },
  {
    id: "components",
    label: "Components",
    href: "/components",
    icon: LayoutGrid,
  },
];

const BAR = "site-header sticky top-0 z-40 w-full border-b border-border";
/** A 36px icon button or link. */
const SQUARE =
  "flex size-9 flex-none items-center justify-center rounded-[6px] border border-border bg-secondary/50 text-muted-foreground transition-colors hover:bg-secondary hover:text-foreground";

/**
 * Global site navbar: 64px, sticky, hairline bottom border. Links and theme toggle remain inline down to
 * 768px (IDE split-screen posture), collapsing into a menu sheet only below 768px. The playground shrinks
 * it to 48px in a short window (compact.css).
 */
export function SiteHeader({ active }: { active?: Active }) {
  return (
    <header className={BAR}>
      <div
        className="site-container flex h-[64px] min-w-0 items-center gap-3 min-[960px]:gap-5"
        data-site-bar
      >
        <Link
          href="/"
          aria-label="Surfacekraft Playground, home"
          className={cn(
            "flex min-w-0 flex-none items-center gap-2.5 rounded-[6px] text-foreground",
            focusRing,
          )}
        >
          <span
            data-site-mark
            className="flex size-8 flex-none items-center justify-center rounded-[6px] border border-[#c7d2fe] bg-[#eef2ff] text-[#4338ca] dark:border-[#6366f1]/35 dark:bg-[#6366f1]/15 dark:text-[#38bdf8]"
          >
            <SurfacekraftMark className="size-[19px] flex-none" />
          </span>
          <span className="flex min-w-0 flex-col gap-0.5 whitespace-nowrap">
            <span className="font-display text-[15px] font-bold leading-none tracking-[-0.015em] min-[960px]:text-[16px]">
              Surfacekraft Playground
            </span>
            <span className="hidden font-mono text-[11px] leading-none text-muted-foreground min-[960px]:inline">
              Microsoft Agent Framework &amp; AG-UI
            </span>
          </span>
        </Link>
        <span
          className="hidden h-7 w-px flex-none bg-border min-[768px]:block"
          aria-hidden="true"
        />
        <nav
          className="hidden min-w-0 items-center gap-1 overflow-x-auto [scrollbar-width:none] min-[768px]:flex"
          aria-label="Main"
        >
          {NAV.map((n) => (
            <NavLink
              key={n.id}
              item={n}
              active={active}
              className="whitespace-nowrap rounded-[6px] px-2.5 py-1.5 text-[13.5px] font-medium min-[960px]:px-3 min-[960px]:text-[14.5px]"
            />
          ))}
        </nav>
        {/* Under 768px all of it moves into the menu sheet so narrow viewports keep the mark and menu button. */}
        <div className="ml-auto flex min-w-0 items-center gap-2">
          <div className="flex min-w-0 items-center gap-2 max-[767px]:hidden">
            <SourceLink />
            <ThemeToggle />
          </div>
          <MenuSheet active={active} />
        </div>
      </div>
    </header>
  );
}

function NavLink({
  item,
  active,
  className,
}: {
  item: Item;
  active?: Active;
  className?: string;
}) {
  const on = active === item.id;
  return (
    <Link
      href={item.href}
      aria-current={on ? "page" : undefined}
      className={cn(
        "transition-colors",
        focusRing,
        on
          ? "bg-secondary text-foreground"
          : "text-muted-foreground hover:bg-secondary/50 hover:text-foreground",
        className,
      )}
    >
      {item.label}
    </Link>
  );
}

/** Light or dark for the whole site; the pick is remembered. */
function ThemeToggle() {
  const dark = useTheme() === "dark";
  return (
    <button
      type="button"
      onClick={() => setTheme(dark ? "light" : "dark")}
      aria-label={dark ? "Switch to light theme" : "Switch to dark theme"}
      title={dark ? "Light theme" : "Dark theme"}
      className={cn(SQUARE, focusRing)}
    >
      {dark ? <Sun className="size-4" /> : <Moon className="size-4" />}
    </button>
  );
}

/** The site's source on GitHub, in a new tab. */
function SourceLink() {
  return (
    <a
      href={SOURCE_URL}
      target="_blank"
      rel="noreferrer"
      aria-label="Source on GitHub"
      title="Source on GitHub"
      className={cn(SQUARE, focusRing)}
    >
      <GitHubIcon className="size-4" />
    </a>
  );
}

/**
 * The menu as a sheet from the right, for screens under 960px: the pages with the current one marked, then
 * the theme and the source pinned at the foot. Radix handles focus, Escape and the backdrop.
 */
function MenuSheet({ active }: { active?: Active }) {
  const [open, setOpen] = useState(false);
  const close = () => setOpen(false);
  const row =
    "group flex h-10 items-center gap-3 rounded-[6px] border px-3 text-[14.5px] font-medium transition-colors";
  const rowOn =
    "border-[#4338ca] bg-[#eef2ff]/70 text-foreground dark:border-[#6366f1] dark:bg-[#121722]";
  const rowOff =
    "border-transparent text-muted-foreground hover:bg-secondary/60 hover:text-foreground";
  const iconCls = "size-[18px] flex-none transition-colors";
  const iconOff = "text-muted-foreground/70 group-hover:text-foreground";
  // On the Components pages the catalog list starts open, so every component is one tap away. Elsewhere it starts
  // shut, so the theme and the source stay a few tab stops from the top instead of 120 links down.
  const pathname = usePathname();
  const current = catalogEntry(pathname);
  const [catalogOpen, setCatalogOpen] = useState(active === "components");
  const [catalogQuery, setCatalogQuery] = useState("");
  const standard = useStandardNames(open && catalogOpen);
  const catalog: Array<{ label: string; items: string[] }> = [
    ...GROUPS.map((g) => ({ label: g.cat, items: g.items })),
    ...(CODE_ANALYZER_NAMES.length
      ? [{ label: "Code Analyzer", items: CODE_ANALYZER_NAMES }]
      : []),
    ...(standard.length
      ? [{ label: "Standard components", items: standard }]
      : []),
  ];
  const normalizedCatalogQuery = catalogQuery.trim().toLowerCase();
  const filteredCatalog = normalizedCatalogQuery
    ? catalog
        .map((g) => ({
          label: g.label,
          items: g.label.toLowerCase().includes(normalizedCatalogQuery)
            ? g.items
            : g.items.filter((name) =>
                name.toLowerCase().includes(normalizedCatalogQuery),
              ),
        }))
        .filter((g) => g.items.length > 0)
    : catalog;
  return (
    <DialogPrimitive.Root open={open} onOpenChange={setOpen}>
      <DialogPrimitive.Trigger
        aria-label="Open menu"
        className={cn(SQUARE, focusRing, "min-[768px]:hidden")}
      >
        <Menu className="size-[18px]" />
      </DialogPrimitive.Trigger>
      <DialogPrimitive.Portal>
        <DialogPrimitive.Overlay className="fixed inset-0 z-50 bg-black/50 backdrop-blur-[2px] data-open:animate-in data-open:fade-in-0 data-closed:animate-out data-closed:fade-out-0 motion-reduce:animate-none" />
        <DialogPrimitive.Content className="fixed inset-y-0 right-0 z-50 flex w-[min(340px,100%)] flex-col border-l border-border bg-[#f8fafc] shadow-[-24px_0_60px_-30px_rgba(0,0,0,0.45)] outline-none dark:bg-[#0b0e14] data-open:animate-in data-open:slide-in-from-right data-open:duration-300 data-closed:animate-out data-closed:slide-out-to-right data-closed:duration-200 motion-reduce:animate-none">
          <div className="flex h-16 flex-none items-center justify-between border-b border-border bg-[#ffffff] pl-5 pr-4 dark:bg-[#080b10]">
            <DialogPrimitive.Title className="flex items-center gap-2.5 font-display text-[15px] font-bold tracking-[-0.015em]">
              <span className="flex size-7 flex-none items-center justify-center rounded-[6px] border border-[#c7d2fe] bg-[#eef2ff] text-[#4338ca] dark:border-[#6366f1]/35 dark:bg-[#6366f1]/15 dark:text-[#38bdf8]">
                <SurfacekraftMark className="size-[17px] flex-none" />
              </span>
              Surfacekraft Playground
            </DialogPrimitive.Title>
            <DialogPrimitive.Close
              aria-label="Close menu"
              className={cn(SQUARE, focusRing)}
            >
              <X className="size-[18px]" />
            </DialogPrimitive.Close>
          </div>
          <DialogPrimitive.Description className="sr-only">
            The pages on this site, the theme and the source
          </DialogPrimitive.Description>

          <div className="flex min-h-0 flex-1 flex-col overflow-y-auto px-4 pb-4 pt-4">
            <nav aria-label="Main" className="flex flex-none flex-col gap-0.5">
              {NAV.filter((n) => n.id !== "components").map((n) => {
                const on = active === n.id;
                return (
                  <Link
                    key={n.id}
                    href={n.href}
                    onClick={close}
                    aria-current={on ? "page" : undefined}
                    className={cn(row, on ? rowOn : rowOff, focusRing)}
                  >
                    <n.icon
                      className={cn(iconCls, on ? "text-foreground" : iconOff)}
                      strokeWidth={1.75}
                      aria-hidden
                    />
                    {n.label}
                  </Link>
                );
              })}
              {/* Components last, as a disclosure: open, it lists the whole catalog. */}
              <button
                type="button"
                aria-expanded={catalogOpen}
                aria-controls="menu-catalog"
                onClick={() => setCatalogOpen((v) => !v)}
                className={cn(
                  row,
                  "w-full text-left",
                  active === "components" ? rowOn : rowOff,
                  focusRing,
                )}
              >
                <LayoutGrid
                  className={cn(
                    iconCls,
                    active === "components" ? "text-foreground" : iconOff,
                  )}
                  strokeWidth={1.75}
                  aria-hidden
                />
                <span className="flex-1">Components</span>
                <ChevronDown
                  className={cn(
                    "size-4 text-muted-foreground transition-transform duration-200",
                    catalogOpen && "rotate-180",
                  )}
                  aria-hidden
                />
              </button>
              {catalogOpen ? (
                <div
                  id="menu-catalog"
                  className="ml-[21px] border-l border-border pb-2 pl-3"
                >
                  <div className="relative mb-2 mt-2">
                    <Search
                      className="pointer-events-none absolute left-2.5 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
                      aria-hidden
                    />
                    <input
                      type="search"
                      value={catalogQuery}
                      onChange={(e) => setCatalogQuery(e.target.value)}
                      aria-label="Filter components"
                      placeholder="Filter components…"
                      data-menu-catalog-search
                      className={cn(
                        "h-9 w-full rounded-[6px] border border-border bg-secondary/40 pl-8 pr-3 text-[13.5px] text-foreground placeholder:text-muted-foreground/80 focus:border-[#4338ca] focus:bg-background focus:outline-none dark:focus:border-[#38bdf8]",
                        focusRing,
                      )}
                    />
                  </div>
                  {!normalizedCatalogQuery ? (
                    <>
                      <CatalogLink
                        href="/components"
                        on={pathname === "/components"}
                        onPick={close}
                      >
                        Overview
                      </CatalogLink>
                      <CatalogLink
                        href="/components/macros"
                        on={current === "macros"}
                        onPick={close}
                      >
                        Macros
                      </CatalogLink>
                    </>
                  ) : null}
                  {filteredCatalog.length === 0 ? (
                    <p className="px-2 py-3 text-[13px] text-muted-foreground">
                      No components matching &ldquo;{catalogQuery.trim()}&rdquo;.
                    </p>
                  ) : (
                    filteredCatalog.map((g) => (
                      <div key={g.label} className="mt-5 first:mt-3">
                        <div className="mb-1 flex h-7 items-center justify-between rounded-[4px] bg-secondary px-2 font-mono text-[11px] font-semibold uppercase tracking-[0.06em] text-muted-foreground">
                          <span>{g.label}</span>
                          <span className="font-mono text-[11px] tabular-nums opacity-75">
                            {g.items.length}
                          </span>
                        </div>
                        {g.items.map((name) => (
                          <CatalogLink
                            key={name}
                            href={`/components/${name}`}
                            on={current === name}
                            onPick={close}
                          >
                            {name}
                          </CatalogLink>
                        ))}
                      </div>
                    ))
                  )}
                </div>
              ) : null}
            </nav>
          </div>

          {/* The foot: the source and the theme, matching the desktop header order. */}
          <div className="flex flex-none items-center justify-end gap-2 border-t border-border px-4 py-4">
            <SourceLink />
            <ThemeToggle />
          </div>
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
}

/**
 * The page a /components/<name> address names, for marking it in the menu's catalog list; "" anywhere else. Every
 * page renders this header, the 404 included, so an address with a malformed escape must not throw here.
 */
function catalogEntry(pathname: string): string {
  const segment = /^\/components\/([^/]+)/.exec(pathname)?.[1];
  if (!segment) return "";
  try {
    return decodeURIComponent(segment);
  } catch {
    return "";
  }
}

/** A component in the menu's catalog list. */
function CatalogLink({
  href,
  on,
  onPick,
  children,
}: {
  href: string;
  on: boolean;
  onPick: () => void;
  children: React.ReactNode;
}) {
  return (
    <Link
      href={href}
      onClick={onPick}
      aria-current={on ? "page" : undefined}
      className={cn(
        "flex h-9 items-center rounded-[6px] border px-2 text-[14px] font-medium transition-colors",
        on
          ? "border-[#4338ca] bg-[#ffffff] text-foreground dark:border-[#6366f1] dark:bg-[#121722]"
          : "border-transparent text-muted-foreground hover:bg-secondary/60 hover:text-foreground",
        focusRing,
      )}
    >
      {children}
    </Link>
  );
}

/**
 * "Skip to content", the first stop on every page. It focuses the page's first <main> (or whatever follows the
 * header), so it works on any page without an id to link to.
 */
export function SkipLink() {
  return (
    <a
      href="#main"
      onClick={(e) => {
        const target =
          document.querySelector<HTMLElement>("main") ??
          document.querySelector<HTMLElement>("header.site-header + *");
        if (!target) return;
        e.preventDefault();
        if (!target.hasAttribute("tabindex"))
          target.setAttribute("tabindex", "-1");
        target.focus();
      }}
      className="sr-only rounded-md bg-foreground px-3 py-2 text-[14px] font-medium text-background focus:not-sr-only focus:fixed focus:left-4 focus:top-3 focus:z-[60]"
    >
      Skip to content
    </a>
  );
}

function GitHubIcon({ className }: { className?: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="currentColor"
      aria-hidden="true"
      className={className}
    >
      <path d="M12 .297c-6.63 0-12 5.373-12 12 0 5.303 3.438 9.8 8.205 11.385.6.113.82-.258.82-.577 0-.285-.01-1.04-.015-2.04-3.338.724-4.042-1.61-4.042-1.61C4.422 18.07 3.633 17.7 3.633 17.7c-1.087-.744.084-.729.084-.729 1.205.084 1.838 1.236 1.838 1.236 1.07 1.835 2.809 1.305 3.495.998.108-.776.417-1.305.76-1.605-2.665-.3-5.466-1.332-5.466-5.93 0-1.31.465-2.38 1.235-3.22-.135-.303-.54-1.523.105-3.176 0 0 1.005-.322 3.3 1.23.96-.267 1.98-.399 3-.405 1.02.006 2.04.138 3 .405 2.28-1.552 3.285-1.23 3.285-1.23.645 1.653.24 2.873.12 3.176.765.84 1.23 1.91 1.23 3.22 0 4.61-2.805 5.625-5.475 5.92.42.36.81 1.096.81 2.22 0 1.606-.015 2.896-.015 3.286 0 .315.21.69.825.57C20.565 22.092 24 17.592 24 12.297c0-6.627-5.373-12-12-12" />
    </svg>
  );
}
