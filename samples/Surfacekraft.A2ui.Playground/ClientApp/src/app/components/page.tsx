import Link from "next/link";
import { ArrowUpRight } from "lucide-react";
import { definitions } from "@/a2ui/catalog/definitions";
import { firstSentence } from "@/a2ui/catalog/prompt-trim";
import { codeAnalyzerOwnDefinitions } from "@/a2ui/code-analyzer/definitions";
import { CODE_ANALYZER_CATALOG_ID } from "@/a2ui/code-analyzer/ids";
import { CODE_ANALYZER_MACROS } from "@/a2ui/code-analyzer/macros";
import { MACROS } from "@/a2ui/macros/macros";
import {
  CATEGORY_ORDER,
  CATEGORY_SLUG,
  ALL_NAMES,
  CODE_ANALYZER_NAMES,
} from "@/components/docs/catalog-index";
import {
  CODE_ANALYZER_TILES,
  DEFAULT_ROW_HEIGHT,
  FLOOR_OVERRIDE,
  INTRINSIC,
  ROW_HEIGHT,
  SCALE_OVERRIDE,
  TILE_FLOOR,
  TILE_LAYOUT,
  TILE_SCALE,
} from "@/components/docs/tile-sizes";
import type { TileSize } from "@/components/docs/tile-sizes";
import { TilePreview } from "@/components/docs/live-preview";
import {
  STANDARD_DOCS_URL,
  STANDARD_NAMES,
  standardDescription,
} from "@/components/docs/standard-index";
import { cn } from "@/lib/utils";

/** 1 col on phones, 2 cols (w shrinks to one cell) below xl, the full 4-col bento from xl up. */
const SPAN: Record<TileSize, string> = {
  s: "col-span-1 row-span-1",
  w: "col-span-1 xl:col-span-2 row-span-1",
  t: "col-span-1 row-span-1 sm:row-span-2",
  l: "col-span-1 sm:col-span-2 row-span-1 sm:row-span-2",
};

const BLURB: Record<string, string> = {
  Layout: "Containers that arrange other components.",
  Content: "Text, media and code.",
  "Data display": "Numbers, people, tables and schedules.",
  Charts: "TanStack Charts, themed to the catalog.",
  Maps: "MapLibre with keyless basemaps that follow the page theme.",
  Inputs: "Form controls that write back to the data model.",
  Feedback: "Alerts, tips, loading and empty states.",
  Domain: "Ready-made cards for common agent answers.",
};

export default function ComponentsOverview() {
  return (
    <div className="max-w-[1080px]">
      <header className="max-w-[680px]">
        <h1 className="font-display text-[32px] font-bold leading-tight tracking-[-0.02em]">
          Components
        </h1>
        <p className="mt-3 max-w-[64ch] text-pretty text-[15.5px] leading-relaxed text-muted-foreground">
          The playground uses all{" "}
          <a
            href="#standard"
            className="text-foreground underline decoration-[#cbd5e1] underline-offset-4 hover:decoration-[#0369a1] dark:decoration-[#334155] dark:hover:decoration-[#38bdf8]"
          >
            {STANDARD_NAMES.length} A2UI v1.0 standard components
          </a>
          . On top of them it adds {ALL_NAMES.length} Playground components
          across {CATEGORY_ORDER.length} categories,{" "}
          <a
            href="#code-analyzer"
            className="text-foreground underline decoration-[#cbd5e1] underline-offset-4 hover:decoration-[#0369a1] dark:decoration-[#334155] dark:hover:decoration-[#38bdf8]"
          >
            {CODE_ANALYZER_NAMES.length} Code Analyzer components
          </a>
          , and{" "}
          <Link
            href="/components/macros"
            className="text-foreground underline decoration-[#cbd5e1] underline-offset-4 hover:decoration-[#0369a1] dark:decoration-[#334155] dark:hover:decoration-[#38bdf8]"
          >
            {MACROS.length + CODE_ANALYZER_MACROS.length} macros
          </Link>{" "}
          that expand into standard components on the server. Each preview is a
          live A2UI surface, rendered from the JSON an agent would send.
        </p>
      </header>

      {CATEGORY_ORDER.map((cat) => {
        const tiles = TILE_LAYOUT[cat];
        return (
          <section
            key={cat}
            id={CATEGORY_SLUG[cat]}
            className="mt-14 scroll-mt-20"
          >
            <div className="mb-4 flex items-baseline gap-3">
              <h2 className="font-display text-[20px] font-semibold tracking-[-0.015em]">
                {cat}
              </h2>
              <span className="font-mono text-[12px] tabular-nums text-[#526074] dark:text-[#7e8da3]">
                {tiles.length}
              </span>
              <p className="ml-auto hidden text-[13px] text-muted-foreground sm:block">
                {BLURB[cat]}
              </p>
            </div>
            <div
              className="grid grid-flow-row-dense grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4"
              style={{
                gridAutoRows: `${ROW_HEIGHT[cat] ?? DEFAULT_ROW_HEIGHT}px`,
              }}
            >
              {tiles.map(([name, size]) => (
                <div
                  key={name}
                  className={cn(
                    "docs-tile group relative flex min-w-0 flex-col overflow-hidden rounded-[10px] border border-border bg-card transition-colors hover:border-[#4338ca] dark:hover:border-[#6366f1]",
                    SPAN[size],
                  )}
                >
                  <div className="min-h-0 flex-1">
                    <TilePreview
                      name={name}
                      scale={SCALE_OVERRIDE[name] ?? TILE_SCALE[size]}
                      floor={FLOOR_OVERRIDE[name] ?? TILE_FLOOR[size]}
                      center={INTRINSIC.has(name)}
                    />
                  </div>
                  <div className="flex h-[58px] flex-none flex-col justify-center border-t border-border px-4">
                    <Link
                      href={`/components/${name}`}
                      className="docs-tile-name text-[13.5px] font-medium text-foreground/90 outline-none after:absolute after:inset-0 after:rounded-[10px] focus-visible:after:ring-2 focus-visible:after:ring-ring"
                    >
                      {name}
                    </Link>
                    <div className="mt-0.5 truncate text-[12.5px] text-muted-foreground">
                      {definitions[name].description}
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </section>
        );
      })}

      <section id="code-analyzer" className="mt-14 scroll-mt-20">
        <div className="mb-4 flex items-baseline gap-3">
          <h2 className="font-display text-[20px] font-semibold tracking-[-0.015em]">
            Code Analyzer
          </h2>
          <span className="font-mono text-[12px] tabular-nums text-[#526074] dark:text-[#7e8da3]">
            {CODE_ANALYZER_TILES.length}
          </span>
          <p className="ml-auto hidden text-[13px] text-muted-foreground sm:block">
            Static .NET analysis components in{" "}
            <code className="font-mono text-[12px] text-foreground/85">
              code-analyzer/v1
            </code>
            .
          </p>
        </div>
        <div
          className="grid grid-flow-row-dense grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4"
          style={{
            gridAutoRows: `${DEFAULT_ROW_HEIGHT}px`,
          }}
        >
          {CODE_ANALYZER_TILES.map(([name, size]) => (
            <div
              key={name}
              className={cn(
                "docs-tile group relative flex min-w-0 flex-col overflow-hidden rounded-[10px] border border-border bg-card transition-colors hover:border-[#4338ca] dark:hover:border-[#6366f1]",
                SPAN[size],
              )}
            >
              <div className="min-h-0 flex-1">
                <TilePreview
                  name={name}
                  scale={SCALE_OVERRIDE[name] ?? TILE_SCALE[size]}
                  floor={FLOOR_OVERRIDE[name] ?? TILE_FLOOR[size]}
                  center={INTRINSIC.has(name)}
                  catalogId={CODE_ANALYZER_CATALOG_ID}
                />
              </div>
              <div className="flex h-[58px] flex-none flex-col justify-center border-t border-border px-4">
                <Link
                  href={`/components/${name}`}
                  className="docs-tile-name text-[13.5px] font-medium text-foreground/90 outline-none after:absolute after:inset-0 after:rounded-[10px] focus-visible:after:ring-2 focus-visible:after:ring-ring"
                >
                  {name}
                </Link>
                <div className="mt-0.5 truncate text-[12.5px] text-muted-foreground">
                  {codeAnalyzerOwnDefinitions[name].description}
                </div>
              </div>
            </div>
          ))}
        </div>
      </section>

      <section id="standard" className="mt-14 scroll-mt-20">
        <div className="mb-4 flex flex-wrap items-baseline gap-x-3 gap-y-1">
          <h2 className="font-display text-[20px] font-semibold tracking-[-0.015em]">
            Standard components
          </h2>
          <span className="font-mono text-[12px] tabular-nums text-[#526074] dark:text-[#7e8da3]">
            {STANDARD_NAMES.length}
          </span>
          <p className="text-[13px] text-muted-foreground sm:ml-auto">
            First-party A2UI v1.0 standard components exported as{" "}
            <code className="font-mono text-[12px] text-foreground/85">
              standardUI
            </code>
            .{" "}
            <a
              href={STANDARD_DOCS_URL}
              target="_blank"
              rel="noreferrer"
              className="inline-flex items-center gap-0.5 text-foreground underline underline-offset-4"
            >
              Spec
              <ArrowUpRight className="size-3.5" />
            </a>
          </p>
        </div>
        <ul className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {STANDARD_NAMES.map((name) => (
            <li key={name} className="min-w-0">
              <Link
                href={`/components/${name}`}
                className="docs-tile block h-full rounded-[10px] border border-border bg-card px-4 py-3 outline-none transition-colors hover:border-[#4338ca] focus-visible:ring-2 focus-visible:ring-ring dark:hover:border-[#6366f1]"
              >
                <span className="docs-tile-name block text-[13.5px] font-medium text-foreground/90">
                  {name}
                </span>
                <span className="mt-0.5 line-clamp-2 block text-[12.5px] leading-relaxed text-muted-foreground">
                  {firstSentence(standardDescription(name))}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      </section>
    </div>
  );
}
