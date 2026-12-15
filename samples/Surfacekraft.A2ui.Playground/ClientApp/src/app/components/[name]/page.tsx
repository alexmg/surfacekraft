import Link from "next/link";
import { notFound } from "next/navigation";
import { ArrowUpRight, ChevronLeft, ChevronRight } from "lucide-react";
import { highlight } from "sugar-high";
import { definitions } from "@/a2ui/catalog/definitions";
import type { ComponentName } from "@/a2ui/catalog/definitions";
import { CATALOG_ID } from "@/a2ui/catalog/ids";
import { firstSentence } from "@/a2ui/catalog/prompt-trim";
import { sampleFor, sampleOps } from "@/a2ui/catalog/samples";
import type { Sample } from "@/a2ui/catalog/samples/types";
import { codeAnalyzerOwnDefinitions } from "@/a2ui/code-analyzer/definitions";
import type { CodeAnalyzerOwnComponentName } from "@/a2ui/code-analyzer/definitions";
import { CODE_ANALYZER_CATALOG_ID } from "@/a2ui/code-analyzer/ids";
import { toExpress } from "@/lib/express-decompile";
import {
  CATEGORY_SLUG,
  FLAT,
  isCodeAnalyzerComponentName,
  isComponentName,
} from "@/components/docs/catalog-index";
import { ComponentTabs } from "@/components/docs/component-tabs";
import type { Code } from "@/components/docs/component-tabs";
import { PropsTable } from "@/components/docs/props-table";
import {
  definitionSource,
  propRows,
  rendererSource,
} from "@/components/docs/source";
import {
  isStandardName,
  STANDARD_DOCS_URL,
  STANDARD_NAMES,
  standardDescription,
} from "@/components/docs/standard-index";
import { StandardProps } from "@/components/docs/standard-props";
import { INTRINSIC } from "@/components/docs/tile-sizes";
import { highlightCode } from "@/components/start/highlight";

/**
 * Every component page is built ahead of time, so an unknown name is the site's own 404. Rendered on demand
 * instead, it would answer with an empty error shell that misses the theme and inherits the catalog's title.
 */
export const dynamicParams = false;

/** The playground's and Code Analyzer's components, then the A2UI v1.0 standard ones. Any other name is a 404. */
export function generateStaticParams() {
  return [...FLAT, ...STANDARD_NAMES].map((name) => ({ name }));
}

export async function generateMetadata({
  params,
}: {
  params: Promise<{ name: string }>;
}) {
  const { name } = await params;
  if (isComponentName(name))
    return {
      title: `${name} | A2UI Components`,
      description: definitions[name].description,
    };
  if (isCodeAnalyzerComponentName(name))
    return {
      title: `${name} | A2UI Components`,
      description: codeAnalyzerOwnDefinitions[name].description,
    };
  if (isStandardName(name))
    return {
      title: `${name} | A2UI Components`,
      description: firstSentence(standardDescription(name)),
    };
  return {};
}

function code(slice: { file: string; code: string | null }): Code {
  return {
    file: slice.file,
    raw: slice.code,
    html: slice.code ? highlight(slice.code) : null,
  };
}

/** The page's sample as A2UI Express: the same operations, decompiled with `toExpress`. */
function expressOf(
  name: string,
  sample: Sample,
  catalogId = CATALOG_ID,
): Code {
  let text: string | null = null;
  try {
    text = toExpress(sampleOps(name, sample, catalogId) as never);
  } catch {
    // The Express tab says the sample does not decompile.
  }
  return {
    file: text
      ? `${text.split("\n").length} lines, A2UI Express`
      : "A2UI Express",
    raw: text,
    html: text ? highlightCode(text, "py") : null,
  };
}

/** Plain-language meaning of common prop names, used when the Zod definition has no .describe(). */
const PROP_HINTS: Record<string, string> = {
  label: "Short label shown with the value or control.",
  value: "The value shown, or the bound value an input reads and writes.",
  title: "Heading shown at the top of the component.",
  subtitle: "Secondary line under the title.",
  description: "Supporting text under the title or label.",
  caption: "Small muted line under the main content.",
  text: "The text content.",
  data: "Rows to plot or list; usually bound to a data-model path.",
  rows: "Row objects keyed by column key.",
  columns: "Column definitions or the number of columns.",
  items: "List of entries to render.",
  children: "Ids of child components (or a template over a data path).",
  child: "Id of the single child component.",
  onAction:
    'Event sent to the agent on click; context values may be { "@path" } bindings read at click time.',
  variant: "Visual variant.",
  tone: "Color tone that carries meaning (positive, negative, warning...).",
  format: "Number formatting for values and axes.",
  unit: "Unit appended to values (for example km or °C).",
  height: "Height in pixels.",
  options: "Choices as { value, label } pairs.",
  placeholder: "Hint shown while the field is empty.",
  hint: "Help text under the field.",
  icon: "Lucide icon name (kebab-case).",
  delta: "Change versus a previous period, for example +4.2%.",
  trend: "Direction of the change: up, down or flat.",
  markers: "Points with name, lat and lon.",
  places: "Places with name, lat, lon and optional address.",
  coordinates: "Route polyline as [lon, lat] pairs.",
  url: "Address of the image or video.",
  image: "Image URL.",
  name: "Name shown as the main label.",
  min: "Lowest allowed or shown value.",
  max: "Highest allowed or shown value.",
  step: "Increment between values.",
  stacked: "Stack series instead of grouping them side by side.",
  horizontal: "Lay bars out horizontally for long labels.",
  gap: "Space between children.",
  justify: "Distribution along the main axis.",
  align: "Alignment along the cross axis.",
  keys: "Keys to show as keyboard chips.",
  tags: "Short labels shown as chips.",
  series: "Numeric values for the sparkline.",
  sample: "Shows a Sample data badge when the numbers are illustrative.",
  links: "Flows as { source, target, value }.",
  currency: "ISO currency code used for formatting.",
  nodes: "Graph nodes with id, label, and optional subtitle, group, tone, weight, and shape.",
  edges: "Graph edges with source, target, and optional label, weight, style, tone, and bidirectional.",
  layout: "Graph layout algorithm: layered, force, radial, or grid.",
  direction: "Flow direction for layered graphs: LR, TB, RL, or BT.",
  directed: "Draw directional arrowheads on edges (defaults to true).",
  interactive: "Enable pan, zoom, node dragging, and click-to-inspect (defaults to true).",
  selectedNode: "Selected node id; bind to a @path to sync clicks into the surface data model.",
  actionLabel: "Label for the optional action button in the graph inspector bar.",
};

function C({ children }: { children: React.ReactNode }) {
  return (
    <code className="whitespace-nowrap rounded-[4px] bg-secondary px-1.5 py-0.5 font-mono text-[12px] text-foreground">
      {children}
    </code>
  );
}

const BINDINGS = (
  <>
    In A2UI 1.0 any value may also be a <C>{'{ "@path" }'}</C> binding into the
    surface data model or a <C>{'{ "@call" }'}</C> function call.
  </>
);

export default async function ComponentPage({
  params,
}: {
  params: Promise<{ name: string }>;
}) {
  const { name } = await params;
  if (isComponentName(name)) return <PlaygroundComponent name={name} />;
  if (isCodeAnalyzerComponentName(name))
    return <CodeAnalyzerComponent name={name} />;
  if (isStandardName(name)) return <StandardComponent name={name} />;
  notFound();
}

/* ---------- the playground's own components ---------- */

function PlaygroundComponent({ name }: { name: ComponentName }) {
  const def = definitions[name];
  const sample = sampleFor(name);
  const props = propRows(name).map((p) => ({
    ...p,
    description: p.description ?? PROP_HINTS[p.name] ?? null,
  }));
  const i = FLAT.indexOf(name);

  return (
    <div className="flex gap-12">
      <article className="min-w-0 max-w-[860px] flex-1">
        <Breadcrumb
          section={def.category}
          href={`/components#${CATEGORY_SLUG[def.category]}`}
          name={name}
        />

        <div className="mt-4 flex flex-wrap items-center gap-3">
          <h1 className="font-display text-[32px] font-bold leading-tight tracking-[-0.02em]">
            {name}
          </h1>
          <span className="rounded-[4px] border border-border bg-secondary px-2 py-0.5 font-mono text-[11.5px] font-medium text-muted-foreground">
            {def.category}
          </span>
        </div>
        <p className="mt-2.5 max-w-[640px] text-pretty text-[15.5px] leading-relaxed text-muted-foreground">
          {def.description}
        </p>

        {sample ? (
          <section id="preview" className="mt-8 scroll-mt-20">
            <h2 className="sr-only">Preview</h2>
            <ComponentTabs
              name={name}
              intrinsic={INTRINSIC.has(name)}
              wide={!!sample.wide}
              express={expressOf(name, sample)}
              definition={code(definitionSource(name))}
              renderer={code(rendererSource(name))}
            />
          </section>
        ) : null}

        <section id="props" className="mt-14 scroll-mt-20">
          <h2 className="font-display text-[21px] font-semibold tracking-[-0.015em]">
            Props
          </h2>
          <p className="mt-2 text-[14px] text-muted-foreground">
            Generated from the Zod definition. {BINDINGS}
          </p>
          <PropsTable rows={props} />
        </section>

        <Pager prev={FLAT[i - 1]} next={FLAT[i + 1]} />
      </article>

      <OnThisPage
        links={[
          ...(sample ? [["#preview", "Preview"] as const] : []),
          ["#props", `Props (${props.length})`],
        ]}
      />
    </div>
  );
}

/* ---------- Code Analyzer components ---------- */

function CodeAnalyzerComponent({
  name,
}: {
  name: CodeAnalyzerOwnComponentName;
}) {
  const def = codeAnalyzerOwnDefinitions[name];
  const sample = sampleFor(name);
  const props = propRows(name).map((p) => ({
    ...p,
    description: p.description ?? PROP_HINTS[p.name] ?? null,
  }));
  const i = FLAT.indexOf(name);

  return (
    <div className="flex gap-12">
      <article className="min-w-0 max-w-[860px] flex-1">
        <Breadcrumb
          section="Code Analyzer"
          href="/components#code-analyzer"
          name={name}
        />

        <div className="mt-4 flex flex-wrap items-center gap-3">
          <h1 className="font-display text-[32px] font-bold leading-tight tracking-[-0.02em]">
            {name}
          </h1>
          <span className="rounded-[4px] border border-border bg-secondary px-2 py-0.5 font-mono text-[11.5px] font-medium text-muted-foreground">
            Code Analyzer v1
          </span>
        </div>
        <p className="mt-2.5 max-w-[640px] text-pretty text-[15.5px] leading-relaxed text-muted-foreground">
          {def.description}
        </p>

        {sample ? (
          <section id="preview" className="mt-8 scroll-mt-20">
            <h2 className="sr-only">Preview</h2>
            <ComponentTabs
              name={name}
              intrinsic={INTRINSIC.has(name)}
              wide={!!sample.wide}
              catalogId={CODE_ANALYZER_CATALOG_ID}
              express={expressOf(name, sample, CODE_ANALYZER_CATALOG_ID)}
              definition={code(definitionSource(name))}
              renderer={code(rendererSource(name))}
            />
          </section>
        ) : null}

        <section id="props" className="mt-14 scroll-mt-20">
          <h2 className="font-display text-[21px] font-semibold tracking-[-0.015em]">
            Props
          </h2>
          <p className="mt-2 text-[14px] text-muted-foreground">
            Generated from the Zod definition. {BINDINGS}
          </p>
          <PropsTable rows={props} />
        </section>

        <Pager prev={FLAT[i - 1]} next={FLAT[i + 1]} />
      </article>

      <OnThisPage
        links={[
          ...(sample ? [["#preview", "Preview"] as const] : []),
          ["#props", `Props (${props.length})`],
        ]}
      />
    </div>
  );
}

/* ---------- the A2UI v1.0 standard components ---------- */

function StandardComponent({ name }: { name: string }) {
  const sample = sampleFor(name);
  const i = STANDARD_NAMES.indexOf(name);

  return (
    <div className="flex gap-12">
      <article className="min-w-0 max-w-[860px] flex-1">
        <Breadcrumb
          section="Standard components"
          href="/components#standard"
          name={name}
        />

        <div className="mt-4 flex flex-wrap items-center gap-3">
          <h1 className="font-display text-[32px] font-bold leading-tight tracking-[-0.02em]">
            {name}
          </h1>
          <span className="rounded-[4px] border border-border bg-secondary px-2 py-0.5 font-mono text-[11.5px] font-medium text-muted-foreground">
            A2UI v1.0 standard
          </span>
        </div>
        <p className="mt-2.5 max-w-[640px] text-pretty text-[15.5px] leading-relaxed text-muted-foreground">
          {standardDescription(name)}
        </p>
        <p className="mt-3 max-w-[640px] text-pretty text-[14px] leading-relaxed text-muted-foreground">
          One of the {STANDARD_NAMES.length} components in the first-party{" "}
          <C>standardUI</C> catalog. The playground&apos;s catalog extends it, so
          every agent here can use {name}.{" "}
          <a
            href={STANDARD_DOCS_URL}
            target="_blank"
            rel="noreferrer"
            className="inline-flex items-center gap-0.5 text-foreground underline underline-offset-4"
          >
            A2UI specification
            <ArrowUpRight className="size-3.5" />
          </a>
        </p>

        {sample ? (
          <section id="preview" className="mt-8 scroll-mt-20">
            <h2 className="sr-only">Preview</h2>
            <ComponentTabs
              name={name}
              intrinsic={INTRINSIC.has(name)}
              wide={!!sample.wide}
              express={expressOf(name, sample)}
            />
          </section>
        ) : null}

        <section id="props" className="mt-14 scroll-mt-20">
          <h2 className="font-display text-[21px] font-semibold tracking-[-0.015em]">
            Props
          </h2>
          <p className="mt-2 text-[14px] text-muted-foreground">
            Read from <C>standardUI.manifestComponents</C> in{" "}
            <C>@/a2ui/standard</C>. {BINDINGS}
          </p>
          <StandardProps name={name} />
        </section>

        <Pager prev={STANDARD_NAMES[i - 1]} next={STANDARD_NAMES[i + 1]} />
      </article>

      <OnThisPage
        links={[
          ...(sample ? [["#preview", "Preview"] as const] : []),
          ["#props", "Props"],
        ]}
      />
    </div>
  );
}

/* ---------- shared ---------- */

function Breadcrumb({
  section,
  href,
  name,
}: {
  section: string;
  href: string;
  name: string;
}) {
  return (
    <nav
      aria-label="Breadcrumb"
      className="flex min-w-0 items-center gap-1.5 text-[13px] text-muted-foreground"
    >
      <Link
        href="/components"
        className="transition-colors hover:text-foreground"
      >
        Components
      </Link>
      <ChevronRight className="size-3.5 flex-none opacity-60" />
      <Link
        href={href}
        className="truncate transition-colors hover:text-foreground"
      >
        {section}
      </Link>
      <ChevronRight className="size-3.5 flex-none opacity-60" />
      <span className="truncate text-foreground">{name}</span>
    </nav>
  );
}

function Pager({ prev, next }: { prev?: string; next?: string }) {
  const link =
    "flex h-9 min-w-0 items-center gap-1.5 rounded-[6px] border border-border bg-card px-3 text-[13px] font-medium text-foreground/85 transition-colors hover:border-[#4338ca] hover:bg-secondary hover:text-foreground dark:hover:border-[#6366f1]";
  return (
    <nav
      aria-label="Pagination"
      className="mt-16 flex items-center justify-between gap-4 border-t border-border pt-6"
    >
      {prev ? (
        <Link href={`/components/${prev}`} className={link}>
          <ChevronLeft className="size-4 flex-none" />
          <span className="truncate">{prev}</span>
        </Link>
      ) : (
        <span />
      )}
      {next ? (
        <Link href={`/components/${next}`} className={link}>
          <span className="truncate">{next}</span>
          <ChevronRight className="size-4 flex-none" />
        </Link>
      ) : null}
    </nav>
  );
}

function OnThisPage({
  links,
}: {
  links: ReadonlyArray<readonly [string, string]>;
}) {
  return (
    <aside className="sticky top-[88px] hidden h-fit w-[180px] flex-none xl:block">
      <div className="text-[13px] font-medium text-foreground">
        On this page
      </div>
      <ul className="mt-3 space-y-2 text-[13px] text-muted-foreground">
        {links.map(([href, label]) => (
          <li key={href}>
            <a href={href} className="transition-colors hover:text-foreground">
              {label}
            </a>
          </li>
        ))}
      </ul>
    </aside>
  );
}
