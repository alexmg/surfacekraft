"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";
import { Search, X } from "lucide-react";
import { cn, focusRing } from "@/lib/utils";
import { CODE_ANALYZER_NAMES, GROUPS } from "./catalog-index";

/** `standard`: the A2UI v1.0 standard component names, listed after the playground's and Code Analyzer's own. */
export function DocsSidebar({ standard }: { standard: string[] }) {
  const pathname = usePathname();
  const current = decodeURIComponent(pathname.split("/")[2] ?? "");
  const ref = useRef<HTMLElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const [query, setQuery] = useState("");
  const groups = useMemo(
    () => [
      ...GROUPS.map((g) => ({
        label: g.cat as string,
        items: g.items as string[],
      })),
      { label: "Code Analyzer", items: CODE_ANALYZER_NAMES as string[] },
      { label: "Standard components", items: standard },
    ],
    [standard],
  );
  const totalCount = useMemo(
    () => groups.reduce((acc, g) => acc + g.items.length, 0),
    [groups],
  );
  const normalized = query.trim().toLowerCase();
  const visibleGroups = useMemo(() => {
    if (!normalized) return groups;
    return groups
      .map((g) => {
        const groupMatch = g.label.toLowerCase().includes(normalized);
        return {
          label: g.label,
          items: groupMatch
            ? g.items
            : g.items.filter((n) => n.toLowerCase().includes(normalized)),
        };
      })
      .filter((g) => g.items.length > 0);
  }, [groups, normalized]);

  // Press "/" anywhere outside an editable field to jump straight into the sidebar filter.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== "/" || e.ctrlKey || e.metaKey || e.altKey) return;
      const t = e.target as HTMLElement | null;
      if (
        t &&
        (t.tagName === "INPUT" ||
          t.tagName === "TEXTAREA" ||
          t.tagName === "SELECT" ||
          t.isContentEditable)
      ) {
        return;
      }
      const el = inputRef.current;
      if (!el || el.offsetParent === null) return;
      e.preventDefault();
      el.focus();
      el.select();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  // Keep the active item visible when landing deep in the list.
  useEffect(() => {
    const aside = ref.current;
    const el = aside?.querySelector<HTMLElement>('[aria-current="page"]');
    if (!aside || !el) return;
    const top = el.offsetTop - aside.clientHeight / 2;
    if (
      el.offsetTop < aside.scrollTop + 40 ||
      el.offsetTop > aside.scrollTop + aside.clientHeight - 60
    )
      aside.scrollTop = Math.max(0, top);
  }, [current]);
  return (
    <aside
      ref={ref}
      className="docs-scroll sticky top-16 hidden h-[calc(100dvh-4rem)] w-[220px] flex-none overflow-y-auto pb-8 pr-4 pt-6 md:block"
    >
      <div className="sticky top-0 z-10 -mx-0.5 mb-3 bg-background/95 pb-2 pt-0.5 backdrop-blur-sm">
        <div className="relative">
          <Search
            className="pointer-events-none absolute left-2.5 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
            aria-hidden
          />
          <input
            ref={inputRef}
            type="search"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === "Escape" && query) {
                e.preventDefault();
                setQuery("");
              }
            }}
            aria-label="Filter components"
            placeholder={`Filter ${totalCount} components…`}
            data-docs-search
            className={cn(
              "h-8 w-full rounded-[6px] border border-border bg-secondary/40 pl-8 pr-7 text-[12.5px] text-foreground placeholder:text-muted-foreground/80 transition-colors hover:border-foreground/25 focus:border-[#4338ca] focus:bg-background focus:outline-none dark:focus:border-[#38bdf8]",
              focusRing,
            )}
          />
          {query ? (
            <button
              type="button"
              onClick={() => {
                setQuery("");
                inputRef.current?.focus();
              }}
              aria-label="Clear filter"
              className="absolute right-1.5 top-1/2 flex size-5 -translate-y-1/2 items-center justify-center rounded-[4px] text-muted-foreground hover:text-foreground"
            >
              <X className="size-3" aria-hidden />
            </button>
          ) : (
            <kbd
              aria-hidden
              className="pointer-events-none absolute right-2 top-1/2 -translate-y-1/2 rounded-[4px] border border-border bg-background px-1 font-mono text-[10.5px] text-muted-foreground"
            >
              /
            </kbd>
          )}
        </div>
      </div>
      <nav aria-label="Components" className="text-[13.5px]">
        {!normalized ? (
          <>
            <SideLink href="/components" active={pathname === "/components"}>
              Overview
            </SideLink>
            <SideLink href="/components/macros" active={current === "macros"}>
              Macros
            </SideLink>
          </>
        ) : null}
        {visibleGroups.length === 0 ? (
          <p className="px-2 py-4 text-[12.5px] text-muted-foreground">
            No components matching &ldquo;{query.trim()}&rdquo;.
          </p>
        ) : (
          visibleGroups.map((g) => (
            <div key={g.label} className="mt-6 first:mt-2">
              <div className="mb-1 flex items-center justify-between px-2 text-[12.5px] font-medium text-muted-foreground">
                <span>{g.label}</span>
                <span className="font-mono text-[11px] tabular-nums text-[#526074] dark:text-[#7e8da3]">
                  {g.items.length}
                </span>
              </div>
              {g.items.map((n) => (
                <SideLink
                  key={n}
                  href={`/components/${n}`}
                  active={current === n}
                >
                  {n}
                </SideLink>
              ))}
            </div>
          ))
        )}
      </nav>
    </aside>
  );
}

function SideLink({
  href,
  active,
  children,
}: {
  href: string;
  active: boolean;
  children: React.ReactNode;
}) {
  return (
    <Link
      href={href}
      aria-current={active ? "page" : undefined}
      className={cn(
        "flex h-[30px] items-center rounded-[6px] border px-2 font-medium transition-colors",
        active
          ? "border-[#4338ca] bg-[#ffffff] text-foreground dark:border-[#6366f1] dark:bg-[#121722]"
          : "border-transparent text-foreground/75 hover:bg-secondary/70 hover:text-foreground",
        focusRing,
      )}
    >
      {children}
    </Link>
  );
}
