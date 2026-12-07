---
name: Surfacekraft Public Site
description: Obsidian Signal Compiler Workbench — a dark-ground compiler workbench where .NET 10 Express and C# operations compile through Expose, Bind, and Hydrate onto an architectural-grid renderer stage.
colors:
  obsidian-ground: "#0b0e14"
  obsidian-well: "#080b10"
  carbon-panel: "#121722"
  carbon-elevated: "#171e2c"
  graphite-stage: "#1d2432"
  steel-hairline: "#242d3f"
  steel-strong: "#334155"
  steel-subtle: "#1b2232"
  chalk-ink: "#f8fafc"
  slate-text: "#e2e8f0"
  slate-muted: "#94a3b8"
  slate-dim: "#64748b"
  pure-white: "#ffffff"
  signal-cyan: "#38bdf8"
  signal-indigo: "#6366f1"
  signal-indigo-bright: "#818cf8"
  signal-emerald: "#10b981"
  signal-emerald-bright: "#34d399"
  alabaster-ground: "#f8fafc"
  alabaster-sidebar: "#f1f5f9"
  alabaster-border: "#cbd5e1"
  slate-ink-light: "#0f172a"
  slate-muted-light: "#475569"
  doc-sky-ink: "#0369a1"
  doc-indigo-ink: "#4338ca"
typography:
  display:
    fontFamily: "'Miranda Sans', ui-sans-serif, system-ui, sans-serif"
    fontSize: "3.15rem"
    fontWeight: 700
    lineHeight: 1.08
    letterSpacing: "-0.025em"
  headline:
    fontFamily: "'Miranda Sans', ui-sans-serif, system-ui, sans-serif"
    fontSize: "2.15rem"
    fontWeight: 700
    lineHeight: 1.12
    letterSpacing: "-0.02em"
  title:
    fontFamily: "'Miranda Sans', ui-sans-serif, system-ui, sans-serif"
    fontSize: "1.22rem"
    fontWeight: 600
    lineHeight: 1.24
    letterSpacing: "-0.01em"
  body:
    fontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif"
    fontSize: "1.03rem"
    fontWeight: 400
    lineHeight: 1.56
  label:
    fontFamily: "'Chivo Mono Variable', 'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace"
    fontSize: "0.74rem"
    fontWeight: 600
    lineHeight: 1.35
    letterSpacing: "0.04em"
  code:
    fontFamily: "'Chivo Mono Variable', 'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace"
    fontSize: "0.74rem"
    fontWeight: 400
    lineHeight: 1.46
rounded:
  xs: "4px"
  sm: "6px"
  md: "10px"
spacing:
  xs: "4px"
  sm: "10px"
  md: "16px"
  lg: "24px"
  grid: "26px"
  xl: "40px"
  2xl: "60px"
components:
  button-primary:
    backgroundColor: "{colors.pure-white}"
    textColor: "{colors.obsidian-ground}"
    rounded: "{rounded.sm}"
    padding: "0.66rem 1.18rem"
  button-primary-hover:
    backgroundColor: "{colors.slate-text}"
    textColor: "{colors.obsidian-ground}"
  button-secondary:
    backgroundColor: "{colors.carbon-elevated}"
    textColor: "{colors.slate-text}"
    rounded: "{rounded.sm}"
    padding: "0.66rem 1.14rem"
  button-secondary-hover:
    backgroundColor: "#1d2638"
  workbench-shell:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.slate-text}"
    rounded: "{rounded.md}"
  code-pane:
    backgroundColor: "{colors.obsidian-well}"
    textColor: "{colors.slate-text}"
  wire-tab:
    textColor: "{colors.slate-muted}"
    typography: "{typography.label}"
    rounded: "{rounded.xs}"
    padding: "0.24rem 0.5rem"
  wire-tab-active:
    backgroundColor: "{colors.carbon-elevated}"
    textColor: "{colors.chalk-ink}"
  stage-button:
    backgroundColor: "#0e131d"
    textColor: "{colors.slate-muted}"
    rounded: "{rounded.sm}"
    padding: "0.85rem 0.9rem"
  stage-button-selected:
    backgroundColor: "#172033"
    textColor: "{colors.chalk-ink}"
  skin-button:
    textColor: "{colors.slate-muted}"
    rounded: "{rounded.xs}"
    padding: "0.34rem 0.62rem"
  skin-button-pressed:
    backgroundColor: "#1d2536"
    textColor: "{colors.pure-white}"
  branch-chip:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.slate-muted}"
    typography: "{typography.label}"
    rounded: "{rounded.xs}"
    padding: "0.42rem 0.78rem"
  branch-chip-pressed:
    backgroundColor: "#1d2638"
    textColor: "{colors.pure-white}"
  package-card:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.slate-text}"
    rounded: "{rounded.md}"
    padding: "1.25rem"
  copy-command:
    backgroundColor: "{colors.obsidian-well}"
    textColor: "{colors.slate-text}"
    typography: "{typography.code}"
    rounded: "{rounded.xs}"
    padding: "0.38rem 0.65rem"
  version-panel:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.slate-muted}"
    rounded: "{rounded.md}"
  quickstart-panel:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.slate-text}"
    rounded: "{rounded.md}"
  docs-sidebar-current:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.chalk-ink}"
    rounded: "{rounded.sm}"
    padding: "0.42rem 0.65rem"
---

# Design System: Surfacekraft Public Site

Scope: the public Astro + Starlight landing and documentation site in `site/`. The Playground workbench (`samples/Surfacekraft.A2ui.Playground/ClientApp/DESIGN.md`) maintains its own independent design system and is not governed here.

## Overview

**Creative North Star: "Obsidian Signal Compiler Workbench"**

The site frames Surfacekraft as a dark-ground compiler workbench where typed `.NET 10` C# builders and `A2UI Express` operations compile visibly across three pipeline stages—`01 Expose · createSurface`, `02 Bind · updateDataModel`, and `03 Hydrate · updateComponents`—onto an architectural-grid renderer stage. Visitors switch wire views (`Express`, `v1.0 JSON`, `C# Agent`, `Retry`) on the left, step or replay the compilation spine in the center, and switch the live rendered `Surfacekraft.A2ui.Extensions.AI` surface across `A2UI`, `shadcn/ui`, `Material 3`, and `BYOC` on the right with `0 BYTES CHANGED`.

The visual personality is precision-machined, restrained, and mechanism-forward: deep obsidian-slate grounds (`#0b0e14`) and carbon panels (`#121722`) keep chrome quiet so pure-white primary actions (`#ffffff`) and three strictly semantic IDE telemetry signals—cyan data pointers, indigo component graph tokens, and emerald validation badges—carry immediate diagnostic meaning. Self-hosted geometric grotesk `Miranda Sans` anchors display headlines and package titles, `Source Sans 3 Variable` carries calm technical prose, and `Chivo Mono Variable` runs every operation line, command well, and control label.

The system rejects centered SaaS hero clichés, decorative eyebrow kickers above headings, ungrounded glow soup, and unsubstantiated social proof. Copy refers to the ecosystem consistently as **Surfacekraft** (per `PRODUCT.md`), pairing dark-mode workbench rigor on `/` with full Dark ("Obsidian Signal Workbench Mode") and Light ("Alabaster Spec Sheet Mode") parity across `/docs/*`.

**Key Characteristics:**
- Three-band dark cadence: Hero + 3-column Compiler Workbench (`#0b0e14`) → 2-column Modular Packages Grid with branch filters (`#0b0e14`, top hairline `#1b2232`) → Protocol Versions & 3-tab Quickstart (`#080b10`, top border `#242d3f`).
- Architectural-grid renderer stage: a matte-graphite canvas (`#1d2432` with `26px × 26px` `rgba(148, 163, 184, 0.14)` lines) framing the progressive `Expose` → `Bind` → `Hydrate` surface and four live renderer skins.
- Three-font engineering voice: self-hosted `Miranda Sans` display/headings, `Source Sans 3 Variable` reading prose, and `Chivo Mono Variable` code, controls, and tabular telemetry.
- Semantic-only telemetry accents: Cyan (`#38bdf8`), Indigo (`#6366f1` / `#818cf8`), and Emerald (`#10b981` / `#34d399`) encode pipeline state, validation, and data pointers—never decorative filler.
- Starlight dual-theme parity: dark docs mirror the Obsidian workbench tokens while light docs ("Alabaster Spec Sheet Mode") shift to `#f8fafc` / `#ffffff` grounds with `#0369a1` sky ink and `#4338ca` indigo accents for crisp contrast.

## Colors

A cool obsidian-slate neutral architecture paired with high-contrast pure-white primary CTAs and three strictly semantic telemetry accents (cyan, indigo, emerald), plus a light-mode Alabaster spec-sheet scale for documentation.

### Primary
- **Pure White** (`#ffffff`): Primary CTA fill (`Get started ->`) in the hero and masthead, hero `h1` headline ink, section heading ink, and active segmented skin labels (`#0b0e14` inverse label text on white buttons).
- **Signal Cyan** (`#38bdf8`): Data-binding telemetry accent—Express `$/build/*` data pointers, JSON `updateDataModel` keys, active stage step numerals (`01`–`03`), `COPY` / `COPY SNIPPET` action ink, Mermaid sequence connectors, keyboard `:focus-visible` outlines on dark, and dark docs accent (`--sw-doc-accent`).
- **Doc Sky Ink** (`#0369a1`): Light-mode Starlight documentation accent (`--sw-doc-accent` under `[data-theme='light']`), stepping cyan luminance down to pass contrast on `#ffffff` and `#f8fafc` Alabaster pages.

### Secondary
- **Signal Indigo** (`#6366f1`): Active compilation stage border (`[aria-selected='true']`), active package branch filter border (`[aria-pressed='true']`), and Starlight `--sl-color-accent` in dark mode.
- **Signal Indigo Bright** (`#818cf8`): Component graph tokens (`A2uiGenerator`, `Card`, `Column`, `Badge`, `Button`), Mermaid node borders, and dark docs active sidebar border (`--sw-doc-accent-strong`).
- **Doc Indigo Ink** (`#4338ca`): Light-mode Starlight active sidebar border, brand mark ink, `:focus-visible` outline, and Mermaid primary border (`--sw-doc-accent-strong` / `--sl-color-accent`).

### Tertiary
- **Signal Emerald** (`#10b981`) / **Signal Emerald Bright** (`#34d399`): Schema validation confirmation (`SCHEMA VALID` badge on `#10b981` 14% tint fill and 35% border) and `READY` badge on the hydrated A2UI preview card.

### Neutral
- **Obsidian Ground** (`#0b0e14`): Primary landing ground (Band 1 and Band 2), sticky masthead base (`rgba(11, 14, 20, 0.94)`), dark Starlight page and sidebar ground, and primary white-CTA text ink.
- **Obsidian Well** (`#080b10`): Recessed code and command housings—left wire operations pane, Band 3 closing ground, quickstart `<pre>` code body, `dotnet add package` copy buttons, Starlight nav bar, and dark scrollbar tracks.
- **Carbon Panel** (`#121722`): Primary structural containers—workbench outer shell, center pipeline column, modular package cards, version matrix panel, quickstart panel, and dark docs surfaces (`--sw-doc-surface`).
- **Carbon Elevated** (`#171e2c`): Secondary CTA fill, active wire/quickstart tab fill, replay button hover fill, inline code chips in dark docs, and elevated dark docs table/Mermaid headers (`--sw-doc-elevated`).
- **Graphite Stage** (`#1d2432`): Right-hand architectural-grid preview stage canvas (evolved from `#141923` in the direction brief to separate the matte canvas cleanly from `#121722` panels).
- **Steel Hairline** (`#242d3f`) / **Steel Subtle** (`#1b2232`) / **Steel Strong** (`#334155`): `1px` structural borders, band separators, card dividers, hover borders, and dark scrollbar thumbs.
- **Chalk Ink** (`#f8fafc`) / **Slate Text** (`#e2e8f0`) / **Slate Muted** (`#94a3b8`) / **Slate Dim** (`#64748b`): Primary high-luminance headings/code, reading prose, muted descriptions/inactive controls, and dim scrollbar/subtext tokens on dark grounds.
- **Alabaster Scale** (`#f8fafc`, `#f1f5f9`, `#cbd5e1`, `#0f172a`, `#475569`): Light-mode Starlight documentation ground, sidebar/elevated headers, borders, primary ink, and muted prose.

### Named Rules
**The Semantic Telemetry Rule.** Cyan (`#38bdf8`), Indigo (`#6366f1` / `#818cf8`), and Emerald (`#10b981` / `#34d399`) exist exclusively to signify compilation stage, data pointers, component nodes, validation status, and focus rings—never decorative gradients, hero washes, or large filled sections.

**The Dual-Mode Accent Contrast Rule.** On dark workbench grounds, use `#38bdf8` cyan and `#818cf8` indigo; in Alabaster light docs mode (`[data-theme='light']`), shift `--sw-doc-accent` to `#0369a1` and `--sw-doc-accent-strong` to `#4338ca` so interactive links, code tokens, and active states retain crisp contrast.

## Typography

**Display Font:** Miranda Sans (self-hosted WOFF2 weights `500`, `600`, `700`; fallback `ui-sans-serif, system-ui, sans-serif`)
**Body Font:** Source Sans 3 Variable (with `'Source Sans 3', ui-sans-serif, system-ui, sans-serif` fallback)
**Label / Mono Font:** Chivo Mono Variable (with `'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace` fallback)

**Character:** Tight geometric display headlines in `Miranda Sans` establish crisp compiler authority above the workbench, while `Source Sans 3 Variable` delivers clean technical legibility and `Chivo Mono Variable` enforces aligned, tabular precision across code, stage indices, and package metrics.

### Hierarchy
- **Display** (`Miranda Sans` 700, `clamp(2.15rem, 3.55vw, 3.15rem)`, `1.08` line-height, `-0.025em` tracking): Landing hero `h1` (`Stream Typed UI. Render Anywhere.`).
- **Headline** (`Miranda Sans` 700, `clamp(1.65rem, 2.5vw, 2.15rem)`, `1.12` line-height, `-0.02em` tracking): Landing Band 2 and Band 3 `h2` headings; Starlight docs `h1` (`clamp(2.05rem, 3.1vw, 2.55rem)`, `1.12` line-height, `-0.02em` tracking) and `h2`–`h4` (weight `600`, `1.26–1.3` line-height).
- **Title** (`Miranda Sans` 600–700, `1.08rem`–`1.22rem`, `-0.01em` tracking): Modular package names (`1.22rem`, `600`), masthead/docs `Surfacekraft` wordmark (`1.15rem–1.18rem`, `700`), and protocol version numbers (`1.08rem`, `700`).
- **Body** (`Source Sans 3 Variable` 400–600, `0.92rem`–`1.08rem`, `1.52–1.68` line-height): Hero lead (`60ch` max), section descriptions (`58ch` max), package explanations, stage labels (`0.9rem`, `600`), and Starlight docs column (`1.03rem` / `1.68` inside `46rem` content width).
- **Label** (`Chivo Mono Variable` 500–700, `0.66rem`–`0.78rem`, `0.03em`–`0.04em` tracking, uppercase for replay, schema badge, bytes metric, table heads, sidebar group labels): Toolbar tabs, filter chips, version badges, section badges (`DOCS · V1.0`), and prominent `1.15rem` bold stage step indices (`01`–`03`).
- **Code** (`Chivo Mono Variable` 400, `0.74rem`–`0.78rem`, `1.46–1.55` line-height): Left wire operations pane (`0.74rem`), `dotnet add package` copy buttons (`0.74rem`), quickstart `<pre>` body (`0.78rem`), and Starlight Expressive Code blocks.

### Named Rules
**The Three-Voice Signal Rule.** `Miranda Sans` owns display headlines, section heads, package titles, and version numerals; `Source Sans 3 Variable` carries prose, nav links, and button labels; `Chivo Mono Variable` handles every code block, wire tab, stage step index, badge, and tabular readout.

**The Tabular Telemetry Rule.** Enforce `font-variant-numeric: tabular-nums` across `.sw-brand-badge`, `.sw-schema-badge`, `.sw-stage-step`, `.sw-bytes-metric`, `.sw-pkg-code`, `.sw-card-badge`, `.sw-card-sub`, docs badges, Mermaid headers, and table cells so live stage and skin switches never cause horizontal jitter.

## Layout

All landing bands share a centered `84rem` max-width container with `1rem` horizontal padding on mobile and `1.5rem` at `≥48rem`. Band 1 opens left-aligned above the fold with headline, 2-line lead (`60ch` max), and primary/secondary button cluster, immediately followed by the full-width 3-column compiler workbench (`grid-template-columns: minmax(0, 1.06fr) minmax(15.2rem, 0.56fr) minmax(0, 1.04fr)` at `≥60rem`, `min-height: 23.25rem`). Inside the right preview stage, the skin bar switches from a 2-column grid to a single inline row at `≥34rem`, over a `26px × 26px` architectural grid.

Band 2 aligns its heading and branch filter bar into a row at `≥60rem` above a 2-column package grid at `≥54rem` (`1rem` gap), where an odd final visible card spans `1 / -1`. Band 3 pairs the protocol version panel and 3-tab quickstart panel at `≥60rem` (`1.04fr / 0.96fr`, `1.65rem` gap); below `40rem` (`max-width: 39.99rem`), `.sw-version-table` hides `<thead>` and stacks cells vertically per row. Starlight docs set `--sl-nav-height: 4rem` and `--sl-content-width: 46rem`, revealing right-hand header controls at `50rem` and top section links at `64rem`.

### Named Rules
**The First-Viewport Workbench Rule.** Keep the left-aligned hero pitch, primary CTA cluster, and complete 3-column compilation workbench visible above the fold on desktop without pushing the interactive renderer stage off-screen.

## Elevation & Depth

A predominantly flat, tonal-and-hairline architecture (`#080b10` recessed wells → `#0b0e14` ground → `#121722` panels → `#171e2c` elevated controls → `#1d2432` stage, separated by `1px` `#242d3f` and `#1b2232` borders) with targeted ambient depth reserved for the sticky masthead blur, the primary workbench shell, the selected pipeline stage card, and the floating preview surface card inside the stage.

### Shadow Vocabulary
- **Workbench Shell** (`box-shadow: 0 24px 56px rgba(0, 0, 0, 0.55)`): Grounds `.sw-workbench` as the hero focal instrument above `#0b0e14`.
- **Selected Pipeline Stage** (`box-shadow: 0 2px 10px rgba(8, 11, 16, 0.45)`): Subtle lift on `.sw-stage-btn[aria-selected='true']` alongside its `#6366f1` border.
- **Floating Preview Card** (`box-shadow: 0 18px 38px rgba(4, 6, 12, 0.55), 0 2px 6px rgba(4, 6, 12, 0.35)`): Elevates `.sw-preview-card` above the `26px × 26px` matte-graphite architectural grid.

### Named Rules
**The Contained Depth Rule.** Only `.sw-workbench`, the active `.sw-stage-btn`, and `.sw-preview-card` cast drop shadows; package cards, version tables, quickstart housings, chips, and documentation panels remain completely shadow-free, relying on stepped surfaces and `1px` borders.

**The Uniform Border Callout Rule.** Starlight `.starlight-aside` callouts override Starlight's thick left stripe (`border-inline-start-width: 1px`) to maintain a uniform `1px` perimeter border across dark and light docs.

## Shapes

Precision toolmaking corners across three compact radii: `4px` (`--sw-radius-xs`) for micro-controls, inline code, wire tabs, replay button, skin buttons, branch filter chips, target/version badges, `dotnet add` copy wells, and scrollbars; `6px` (`--sw-radius-sm`) for buttons, nav links, brand icon frame, pipeline stage cards, segmented skin bar housing, quickstart/docs active nav items, asides, Expressive Code frames, and Mermaid schematic frames; and `10px` (`--sw-radius-md`) for outer structural panels (`.sw-workbench`, `.sw-pkg-card`, `.sw-version-panel`, `.sw-qs-panel`).

*Boundary for Stage Renderer Skins:* Inside `.sw-preview-card`, the four switchable renderer skins intentionally express external system geometry when `data-active-stage="hydrate"` (`10px`/`999px` for A2UI, `8px`/`6px` for `shadcn/ui`, `18px`/`999px` for Material 3, and `0`/`2px` with `2px` border for BYOC). Earlier compilation stages use `6px` dashed wireframe (`expose`) and `8px` cyan-bordered (`bind`).

## Components

Crisp `140ms–200ms` transitions on `cubic-bezier(0.16, 1, 0.3, 1)` (`--sw-ease-out`), collapsing to `0.01ms` under `prefers-reduced-motion: reduce`, with `2px solid #38bdf8` (`2px` offset) focus rings on dark (`#4338ca` on light docs).

### Buttons
- **Shape:** `6px` (`--sw-radius-sm`), `Source Sans 3 Variable` (`0.94rem`, `0.86rem` for `.sw-btn-sm`, `0.88rem` for `.sw-nav-cta`).
- **Primary ("Get started ->"):** Pure White (`#ffffff`) fill and `1px` border, Obsidian Ground (`#0b0e14`) weight-`600` ink, `0.66rem 1.18rem` padding, inline SVG arrow.
- **Hover / Focus:** Shifts fill/border to `#e2e8f0` with `translateY(-1px)` over `140ms`; keyboard focus shows `2px` `#38bdf8` outline (`2px` offset).
- **Secondary ("Open Playground"):** Carbon Elevated (`#171e2c`) fill, `1px` `#242d3f` border, `#e2e8f0` weight-`500` text, `0.66rem 1.14rem` padding; hover shifts to `#1d2638` fill and `#334155` border.

### Compilation Workbench (signature)
A `10px`-radius `#121722` enclosure (`1px` `#242d3f` border) unifying three panes:
- **Left Code Well (`.sw-code-pane`):** `#080b10` ground with `#0b0f17` toolbar housing four `#171e2c`-active wire tabs (`Express`, `v1.0 JSON`, `C# Agent`, `Retry`), emerald status badge (`SCHEMA VALID` / `STREAMING OP 01` / `BOUND $/build/*` / `RETRY · RECOVERED`), syntax-highlighted lines (`.is-active` `rgba(56, 189, 248, 0.09)`, `.is-pending` `0.34` opacity), and bottom stage summary caption.
- **Center Pipeline Spine (`.sw-pipeline-col`):** Three roving-tabindex stage buttons (`01 Expose · createSurface`, `02 Bind · updateDataModel`, `03 Hydrate · updateComponents`) resting at `#0e131d` and activating to `#172033` with `#6366f1` border and `#38bdf8` step numerals, paired with a `0 BYTES CHANGED` footer readout and `Replay` button (`1150ms` step interval; jumps directly to `hydrate` under `prefers-reduced-motion`).
- **Right Architectural-Grid Stage (`.sw-preview-col`):** `#1d2432` stage with `26px` grid, `#0c1018` segmented skin bar (`A2UI`, `shadcn/ui`, `Material 3`, `BYOC` with `BrandMarks` inline SVGs), the live `.sw-preview-card` (`Approve rollout` button emitting v1.0 action logs), and bottom `#080b10` live-region telemetry log.

### Chips and Filters
- **Style:** `.sw-branch-chip` uses `#121722` fill, `1px` `#242d3f` border, `4px` radius, `0.42rem 0.78rem` padding, `Chivo Mono Variable` 500 (`0.74rem`).
- **State:** Hover brightens text to `#f8fafc` and border to `#334155`; `[aria-pressed='true']` activates `#1d2638` fill, `#ffffff` text, and `#6366f1` border.

### Cards / Containers
- **Modular Package Card (`.sw-pkg-card`):** `10px` radius, `#121722` background, `1px` `#242d3f` border (hover `#334155`), `1.25rem` padding, zero shadow. Header pairs `Miranda Sans` `1.22rem` package name + `PKG 01` mono code with a sky-tinted target pill (`rgba(56, 189, 248, 0.1)` fill, `#7dd3fc` text); footer provides a `#080b10` `dotnet add package` copy well (`4px` radius, `#38bdf8` `COPY` tag flashing `COPIED`) and `#93c5fd` guide link.

### Tables and Quickstart Panel
- **Version Matrix (`.sw-version-panel`):** `10px` radius `#121722` panel with `#0e131d` mono uppercase headers, `Miranda Sans` bold version numbers, indigo-tinted status tags (`rgba(99, 102, 241, 0.14)` fill, `#a5b4fc` text), and `#38bdf8` `A2uiVersion.*` enum code.
- **Quickstart Panel (`.sw-qs-panel`):** `10px` radius `#121722` container with `#0e131d` tab bar (`01 · Install SDK`, `02 · Wire UseA2ui`, `03 · Host AG-UI SSE`), `#080b10` `COPY SNIPPET` button, `#080b10` `<pre>` body (`min-height: 11.5rem`), and hairline-topped footer ending in `.sw-btn-sm` primary CTA.

### Navigation
- **Landing Masthead (`.sw-masthead`):** Sticky `rgba(11, 14, 20, 0.94)` bar with `blur(8px)` and `1px` `#1b2232` bottom hairline (`3.75rem` mobile / `4rem` desktop), inline A2UI mark inside an indigo-tinted `6px` badge, `Miranda Sans` wordmark, `.NET 10 · V0.8–V1.0` badge (`hidden` below `48rem`), prose nav links, and white `Get started` pill.
- **Starlight Docs Header & Sidebar:** Reuses the lockup with a `DOCS · V1.0` mono badge, Pagefind search modal, theme selector, and `#121722` GitHub pill; sidebar group labels use uppercase `Chivo Mono Variable` (`0.76rem`), and current pages carry a `1px` `--sw-doc-accent-strong` border (`#818cf8` dark / `#4338ca` light) on `--sw-doc-surface`.

### Docs Callouts and Sequence Schematics
- **Asides & Mermaid:** `.starlight-aside` uses uniform `1px` `--sw-doc-border` (`6px` radius) on `--sw-doc-surface`. Markdown `mermaid` blocks compile via `remarkSignalMermaid` into `.sw-mermaid-frame` (`6px` radius, `#121722` dark / `#ffffff` light) with a `.sw-mermaid-bar` header (`SEQUENCE SCHEMATIC` in `--sw-doc-accent` + `Surfacekraft FLOW`) and theme-reactive diagrams re-rendered on `data-theme` changes.

## Do's and Don'ts

### Do:
- **Do** keep the obsidian-slate ground (`#0b0e14`), carbon panels (`#121722`), recessed `#080b10` code wells, and `#1d2432` architectural-grid stage distinct in tonal hierarchy.
- **Do** reserve Cyan (`#38bdf8`), Indigo (`#6366f1` / `#818cf8`), and Emerald (`#10b981` / `#34d399`) strictly for semantic telemetry, active pipeline/filter borders, validation pills, and focus rings.
- **Do** pair `Miranda Sans` headings with `Source Sans 3 Variable` prose and `Chivo Mono Variable` (`tabular-nums`) for code, stage indices, and telemetry badges.
- **Do** keep shadows confined to `.sw-workbench`, selected `.sw-stage-btn`, and `.sw-preview-card`, leaving package cards, version tables, quickstart panels, and docs surfaces flat and hairline-bordered.
- **Do** shift Starlight light-mode docs accents to `#0369a1` (`--sw-doc-accent`) and `#4338ca` (`--sw-doc-accent-strong`) for accessible contrast on Alabaster grounds.
- **Do** enforce uniform `1px` borders on `.starlight-aside`, roving tabindex on stage/quickstart tablists, and `0.01ms` `prefers-reduced-motion` collapse (including instant Replay jump to `hydrate`).

### Don't:
- **Don't** add eyebrow kickers above hero or section headings, or replace the left-aligned pitch + 3-column workbench with a centered SaaS hero or marketing feature grid.
- **Don't** use raw `#38bdf8` cyan text on light Alabaster (`#f8fafc` / `#ffffff`) doc surfaces; use `#0369a1` instead.
- **Don't** let simulated skin radii (`18px` Material 3, `999px` pills, `0px` BYOC) inside `.sw-preview-card` leak out into workbench or site chrome (`4px` / `6px` / `10px`).
- **Don't** use glyph icons or external icon-font packages; render all brand marks, arrows, and controls as inline SVGs.
- **Don't** import unused fonts (such as `@fontsource/barlow-semi-condensed`) or introduce warm sepia/darkroom tokens into `site/`.
