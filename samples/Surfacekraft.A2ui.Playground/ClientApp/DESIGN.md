---
name: Surfacekraft Playground
description: Obsidian Signal Compiler Workbench — the interactive Surfacekraft workbench, dark by default with an Alabaster Spec Sheet light mode, where you watch a .NET agent write A2UI, line by line, and four interchangeable component libraries render it on a 26px architectural-grid stage.
colors:
  obsidian-ground: "#0b0e14"
  obsidian-well: "#080b10"
  carbon-panel: "#121722"
  carbon-elevated: "#171e2c"
  graphite-stage: "#1d2432"
  steel-hairline: "#242d3f"
  steel-strong: "#334155"
  chalk-ink: "#f8fafc"
  slate-text: "#e2e8f0"
  slate-muted: "#94a3b8"
  slate-dim: "#7e8da3"
  pure-white: "#ffffff"
  signal-cyan: "#38bdf8"
  signal-indigo: "#6366f1"
  signal-indigo-bright: "#818cf8"
  signal-emerald: "#34d399"
  signal-amber: "#fbbf24"
  fault-red: "#f87171"
  alabaster-ground: "#f8fafc"
  alabaster-well: "#f1f5f9"
  alabaster-border: "#cbd5e1"
  slate-ink-light: "#0f172a"
  slate-muted-light: "#475569"
  slate-dim-light: "#526074"
  doc-sky-ink: "#0369a1"
  doc-indigo-ink: "#4338ca"
  doc-emerald-ink: "#047857"
  doc-amber-ink: "#b45309"
  doc-red-ink: "#dc2626"
  generation-line: "#6f6f6f"
  generation-strong: "#a3a3a3"
  generation-field: "rgba(148, 163, 184, 0.14)"
typography:
  display:
    fontFamily: "'Miranda Sans', ui-sans-serif, system-ui, sans-serif"
    fontSize: "32px"
    fontWeight: 700
    lineHeight: 1.08
    letterSpacing: "-0.025em"
  headline:
    fontFamily: "'Miranda Sans', ui-sans-serif, system-ui, sans-serif"
    fontSize: "24px"
    fontWeight: 700
    lineHeight: 1.2
    letterSpacing: "-0.02em"
  title:
    fontFamily: "'Miranda Sans', ui-sans-serif, system-ui, sans-serif"
    fontSize: "20px"
    fontWeight: 600
    lineHeight: 1.3
    letterSpacing: "-0.015em"
  column-title:
    fontFamily: "'Miranda Sans', ui-sans-serif, system-ui, sans-serif"
    fontSize: "14px"
    fontWeight: 600
    lineHeight: 1.4
  prompt:
    fontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif"
    fontSize: "15.5px"
    fontWeight: 400
    lineHeight: 1.5
  body:
    fontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif"
    fontSize: "14px"
    fontWeight: 400
    lineHeight: 1.55
  body-surface:
    fontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif"
    fontSize: "13.5px"
    fontWeight: 400
    lineHeight: 1.625
  label:
    fontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif"
    fontSize: "12.5px"
    fontWeight: 500
    lineHeight: 1.4
  code-line:
    fontFamily: "'Chivo Mono Variable', 'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace"
    fontSize: "13px"
    fontWeight: 400
    lineHeight: 1.75
  mono-meta:
    fontFamily: "'Chivo Mono Variable', 'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace"
    fontSize: "11px"
    fontWeight: 400
    lineHeight: 1.4
rounded:
  xs: "4px"
  sm: "6px"
  md: "8px"
  lg: "10px"
  pill: "999px"
spacing:
  xs: "8px"
  sm: "12px"
  md: "20px"
  lg: "24px"
  grid: "26px"
  xl: "32px"
components:
  button-build:
    backgroundColor: "{colors.pure-white}"
    textColor: "{colors.obsidian-ground}"
    rounded: "{rounded.sm}"
    width: "32px"
    height: "32px"
  button-stop:
    backgroundColor: "{colors.carbon-elevated}"
    textColor: "{colors.chalk-ink}"
    rounded: "{rounded.sm}"
    width: "32px"
    height: "32px"
  button-quiet:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.chalk-ink}"
    rounded: "{rounded.sm}"
    padding: "4px 10px"
  prompt-box:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.chalk-ink}"
    typography: "{typography.prompt}"
    rounded: "{rounded.lg}"
    padding: "8px"
  suggestion-row:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.slate-muted}"
    rounded: "{rounded.sm}"
    padding: "6px 12px"
  surface-chip-selected:
    backgroundColor: "{colors.carbon-elevated}"
    textColor: "{colors.chalk-ink}"
    typography: "{typography.mono-meta}"
    rounded: "{rounded.sm}"
    height: "28px"
    padding: "0 10px"
  user-bubble:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.chalk-ink}"
    rounded: "{rounded.lg}"
    padding: "10px 16px"
  column-head:
    backgroundColor: "{colors.obsidian-ground}"
    textColor: "{colors.chalk-ink}"
    typography: "{typography.column-title}"
    height: "52px"
    padding: "0 20px"
  express-line:
    textColor: "{colors.slate-text}"
    typography: "{typography.code-line}"
    padding: "0 20px 0 8px"
  link-tag:
    backgroundColor: "{colors.signal-cyan}"
    textColor: "{colors.obsidian-ground}"
    typography: "{typography.mono-meta}"
    rounded: "{rounded.xs}"
    padding: "1px 6px"
  surface-card:
    backgroundColor: "{colors.carbon-panel}"
    textColor: "{colors.chalk-ink}"
    rounded: "{rounded.lg}"
  surface-floor:
    backgroundColor: "{colors.graphite-stage}"
    rounded: "{rounded.lg}"
  site-header:
    backgroundColor: "{colors.obsidian-well}"
    textColor: "{colors.chalk-ink}"
    height: "64px"
  generation-frame:
    backgroundColor: "{colors.graphite-stage}"
    textColor: "{colors.generation-line}"
    typography: "{typography.mono-meta}"
    rounded: "{rounded.lg}"
---

# Design System: Surfacekraft Playground

## Overview

**Creative North Star: "Obsidian Signal Compiler Workbench"**

Harmonized with the root `DESIGN.md` for `site/`, the Surfacekraft Playground frames live AI-driven UI generation as a precision compiler workbench. Obsidian Dark mode is the default, paired with an Alabaster Spec Sheet light mode via the header toggle or `?theme=light`.

The front door (`/`, `/playground`) is a desktop-first two-column workbench (`≥1024px` primary, fluid down to `768px` IDE split-screen): on the left, prompts and inline surfaces rendered onto `26px × 26px` architectural-grid stage floors with a built-in resizable `ViewportFrame` (`375px` Mobile / `768px` Tablet / `Full` + drag handle) to inspect responsive layouts without leaving desktop chrome; on the right, the `WritesPane` displaying live A2UI Express lines, A2UI JSON / code editor, strongly-typed C# snippets, surface data model, and OpenTelemetry diagnostics (`BuildPanel`), with bidirectional line-to-component pinning. Companion routes (`/start`, `/components`, `/components/[name]`, `/components/macros`, `/watch`) share the exact same obsidian/alabaster palette, self-hosted three-font voice, and `4px`/`6px`/`10px` hardware corners.

**Key Characteristics:**

- Obsidian-slate dark grounds (`#0b0e14` page, `#080b10` recessed code/header wells, `#121722` panels, `#171e2c` elevated controls, `#1d2432` preview stages) separated by `1px` steel hairlines (`#242d3f` / `#334155`).
- Full Alabaster Spec Sheet light mode (`#f8fafc` ground, `#f1f5f9` wells/stages, `#ffffff` cards/header, `#cbd5e1` borders, `#0369a1` Doc Sky Ink, `#4338ca` Doc Indigo Ink) passing crisp WCAG contrast.
- Self-hosted three-font engineering voice: `Miranda Sans` (500–700) for display headings and column/section titles, `Source Sans 3 Variable` for human prose and UI controls, and `Chivo Mono Variable` (`tabular-nums`) for Express/JSON/C# code, line numbers, badges, and telemetry metrics.
- Architectural-grid stage (`26px × 26px` 1px gridlines) exclusively under generated UI floors (`.wb-floor`, `.docs-stage`, `.docs-tile-preview`, `.bs-canvas`).
- Semantic-only telemetry accents: Signal Cyan (`#38bdf8` dark / `#0369a1` light), Signal Indigo (`#6366f1` & `#818cf8` dark / `#4338ca` light), Emerald (`#34d399` / `#047857`), Amber (`#fbbf24` / `#b45309`), and Red (`#f87171` / `#dc2626`).
- Authentic skin isolation inside `.a2-surface-host` (`Surfacekraft`, `shadcn/ui`, `Material 3`, `BYOC`).

## Colors

### Obsidian Dark Mode (Default)

- **Page Ground** (`--pg-bg`, `--background`): `#0b0e14`
- **Recessed Wells & Sticky Header** (`--pg-surface`, `.site-header`, code scrollers): `#080b10`
- **Carbon Panels & Bubbles** (`--pg-panel`, `--card`): `#121722`
- **Elevated Controls & Active Chips/Tabs** (`--pg-raised`, `--secondary`, `--popover`): `#171e2c`
- **Architectural-Grid Stage Floor** (`--wb-dot-bg`, `.docs-stage`, `.bs-canvas`): `#1d2432` with `26px × 26px` `rgba(148, 163, 184, 0.14)` 1px lines
- **Steel Hairlines** (`--pg-line` `#242d3f`, `--pg-line-strong` `#334155`)
- **Ink Ramp**: Chalk (`#f8fafc`), Slate Text (`#e2e8f0`), Slate Muted (`#94a3b8`), Accessible Faint (`#7e8da3`, ≥4.6:1 on `#0b0e14`/`#121722`)
- **Primary CTAs**: Pure White `#ffffff` fill with `#0b0e14` ink (`bg-primary text-primary-foreground`)
- **Signal Cyan** (`--wb-blue`, `--ring`): `#38bdf8` (active run dot, writing caret, line-to-component outline + `"line n"` tag, Aspire trace links, keyboard focus rings)
- **Signal Indigo** (`--wb-violet-line` `#6366f1`, `--wb-violet` `#818cf8`): hover/active card & switcher borders, brand badge accent, active sidebar border, component tokens
- **Semantic Status**: Emerald `#34d399` (`template` tags, valid status, passing spans), Amber `#fbbf24` (`macro` tags, retry/fallback warnings), Red `#f87171` (errors, failed runs)

### Alabaster Spec Sheet Light Mode (`?theme=light`)

- **Ground**: `#f8fafc` (`--pg-bg`), `#f1f5f9` wells & grid stages (`--pg-surface`), `#ffffff` crisp panels & sticky header (`--pg-panel`, `.site-header`)
- **Borders**: `#cbd5e1` (`--pg-line`), `#94a3b8` (`--pg-line-strong`)
- **Ink**: `#0f172a` (`--foreground`), `#475569` (`--muted-foreground`), `#526074` (`--pg-faint`)
- **Accents**: `#4338ca` Doc Indigo Ink (`--primary`, active borders, focus rings), `#0369a1` Doc Sky Ink (cyan counterpart ≥5.3:1 on white/slate), `#047857` emerald, `#b45309` amber, `#dc2626` red

## Typography

- **Display Font:** `Miranda Sans` (self-hosted WOFF2 weights `500`, `600`, `700`; `font-display`) for landing `h1` (`32px`, `700`, `-0.025em`), route `h1`/`h2` headings (`/start`, `/components`, `/components/[name]`, `/components/macros`, `/watch`), modal/pane titles (`WritesPane`, `CatalogDrawer`, `WorkspaceSwitcher`), and `SiteHeader` wordmark.
- **Body Font:** `Source Sans 3 Variable` (`font-sans`) for all prose, prompts, starter descriptions, menus, buttons, and table copy.
- **Mono Font:** `Chivo Mono Variable` (`font-mono`, `tabular-nums`) for Express lines, A2UI JSON, C# builder snippets, line numbers, badges, span timings, and counters.

## Shapes & Elevation

- **Hardware Corners:**
  - `4px`: Micro-badges (`macro`, `template`, `line n`, MCP/format pills, inline code tags, segmented switcher inner pills).
  - `6px`: Controls (`Build`/`Stop` buttons, nav links, `Design`/`Format`/`Model` triggers, catalog & workspace switchers, step markers, starter icon wells, copy buttons, sidebar links).
  - `8px`–`10px`: Outer panels and cards (`wb-prompt`, starter cards, user bubbles, `.wb-floor` stage containers, `CatalogDrawer`, `WorkspaceSwitcher` popover, `.docs-stage`, code wells, telemetry cards).
  - `2px`: Progress and payload telemetry bars.
- **Contained Depth:** Separation relies on luminance steps (`#080b10` → `#0b0e14` → `#121722` → `#171e2c` → `#1d2432`) and `1px` steel borders; soft elevation shadows are reserved for floating overlays, `.wb-prompt`, active `.wb-line-outline`, and elevated surface cards inside `.a2-surface-host`.

## Preserved Contracts

- Bidirectional `A2UI Express` <-> DOM hover/click highlight & pin outline (`.wb-line-outline`, `data-wb-line-tag`).
- `transitions.dev` UI generation runtime (`useUIGeneration`, `useLandingReveal`, `useDesignSystemRedraw`) and `prefers-reduced-motion` degradation.
- Multi-design-system isolation (`surfacekraft`, `shadcn`, `material`, `byoc`) inside `.a2-surface-host`.
- Interactive Code Analyzer workspace, JSON Editor & live preview, resizable `ViewportFrame` (`Mobile` / `Tablet` / `Full` + drag handle), Catalog Drawer, Watch Replay (`/watch`), Start Wizard (`/start`), and Component Reference (`/components`).
