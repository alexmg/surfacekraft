---
name: A2UI.NET Public Site
description: Surface in Development — an amber darkroom safelight bay and enamel fiber-paper ledger where .NET 10 agent operations visibly resolve into a rendered interface.
colors:
  safelight-amber: "#ffb000"
  safelight-amber-bright: "#ffc43d"
  safelight-amber-high: "#ffd166"
  safelight-amber-tint: "#e2a352"
  safelight-amber-wash: "#d68925"
  amber-ink: "#8a4b00"
  amber-ink-deep: "#663600"
  room-deep: "#160f08"
  room-brown: "#25180d"
  room-elevated: "#322112"
  room-well: "#0e0a06"
  room-rule: "#4a321b"
  room-frame: "#6a4724"
  enamel-paper: "#f6f1e6"
  paper-bright: "#fbf8f1"
  paper-well: "#eae1cf"
  paper-rule: "#d3c5ad"
  muted-on-dark: "#dbc6a4"
  muted-on-light: "#56422d"
typography:
  display:
    fontFamily: "'Permanent Marker', 'Oswald', ui-sans-serif, system-ui, sans-serif"
    fontSize: "4.1rem"
    fontWeight: 400
    lineHeight: 0.98
    letterSpacing: "-0.01em"
  headline:
    fontFamily: "'Oswald', ui-sans-serif, system-ui, sans-serif"
    fontSize: "2.7rem"
    fontWeight: 700
    lineHeight: 1.04
    letterSpacing: "0.01em"
  title:
    fontFamily: "'Oswald', ui-sans-serif, system-ui, sans-serif"
    fontSize: "1.18rem"
    fontWeight: 700
    lineHeight: 1.2
    letterSpacing: "0.01em"
  timer:
    fontFamily: "'Chakra Petch', ui-monospace, SFMono-Regular, monospace"
    fontSize: "1.45rem"
    fontWeight: 700
    lineHeight: 1
    letterSpacing: "0.05em"
  body:
    fontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif"
    fontSize: "1rem"
    fontWeight: 400
    lineHeight: 1.56
  docs-body:
    fontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif"
    fontSize: "1.04rem"
    fontWeight: 400
    lineHeight: 1.68
  label:
    fontFamily: "'Chivo Mono Variable', 'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace"
    fontSize: "0.78rem"
    fontWeight: 600
    lineHeight: 1.35
    letterSpacing: "0.03em"
  code:
    fontFamily: "'Chivo Mono Variable', 'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace"
    fontSize: "0.78rem"
    fontWeight: 400
    lineHeight: 1.5
rounded:
  xs: "2px"
  sm: "4px"
  md: "6px"
spacing:
  xs: "6px"
  sm: "12px"
  md: "16px"
  lg: "24px"
  xl: "38px"
  ruling: "48px"
  band: "56px"
components:
  button-primary:
    backgroundColor: "{colors.safelight-amber}"
    textColor: "{colors.room-deep}"
    typography: "{typography.label}"
    rounded: "{rounded.sm}"
    padding: "12px 21px"
  button-primary-hover:
    backgroundColor: "{colors.safelight-amber-bright}"
    textColor: "{colors.room-deep}"
  button-secondary:
    backgroundColor: "{colors.room-brown}"
    textColor: "{colors.enamel-paper}"
    typography: "{typography.label}"
    rounded: "{rounded.sm}"
    padding: "12px 18px"
  button-secondary-hover:
    backgroundColor: "{colors.room-elevated}"
  developing-bay:
    backgroundColor: "{colors.room-brown}"
    textColor: "{colors.enamel-paper}"
    rounded: "{rounded.md}"
    padding: "17px 18px"
  timer-unit:
    backgroundColor: "{colors.room-well}"
    textColor: "{colors.safelight-amber}"
    typography: "{typography.timer}"
    rounded: "{rounded.sm}"
    padding: "7px 11px"
  stage-tab:
    backgroundColor: "{colors.room-well}"
    textColor: "{colors.muted-on-dark}"
    rounded: "{rounded.xs}"
    padding: "7px 9px"
  stage-tab-active:
    backgroundColor: "{colors.room-elevated}"
    textColor: "{colors.enamel-paper}"
  skin-button:
    backgroundColor: "{colors.room-well}"
    textColor: "{colors.muted-on-dark}"
    typography: "{typography.label}"
    rounded: "{rounded.xs}"
    padding: "5px 7px"
  skin-button-pressed:
    backgroundColor: "{colors.room-elevated}"
    textColor: "{colors.enamel-paper}"
  branch-chip:
    backgroundColor: "{colors.paper-bright}"
    textColor: "{colors.room-deep}"
    typography: "{typography.label}"
    rounded: "{rounded.xs}"
    padding: "7px 14px"
  branch-chip-pressed:
    backgroundColor: "{colors.room-brown}"
    textColor: "{colors.safelight-amber}"
  package-row:
    backgroundColor: "{colors.paper-bright}"
    textColor: "{colors.room-deep}"
    padding: "19px 18px"
  copy-command:
    backgroundColor: "{colors.paper-well}"
    textColor: "{colors.room-deep}"
    typography: "{typography.code}"
    rounded: "{rounded.xs}"
    padding: "8px 12px"
  version-table-head:
    backgroundColor: "{colors.room-elevated}"
    textColor: "{colors.safelight-amber-tint}"
    typography: "{typography.label}"
    padding: "12px 14px"
  quickstart-plate:
    backgroundColor: "{colors.room-brown}"
    textColor: "{colors.enamel-paper}"
    rounded: "{rounded.md}"
  docs-sidebar-current:
    backgroundColor: "{colors.room-brown}"
    textColor: "{colors.enamel-paper}"
    rounded: "{rounded.sm}"
    padding: "7px 10px"
---

# Design System: A2UI.NET Public Site

Scope: the public Astro + Starlight landing and documentation site in `site/`. The Playground workbench (`samples/A2ui.Playground/ClientApp/DESIGN.md`) maintains its own independent design system and is not governed here.

## Overview

**Creative North Star: "Surface in Development"**

The site is a photographic printing darkroom under warm amber safelight, paired with a daylight inspection table of enamel fiber paper. On deep room brown grounds washed by radial amber light, visitors step a live `.NET 10` `UseA2ui` stream through four timed chemical stages—from latent grease-pencil blueprint to fixed print—watching Express/JSON wire operations resolve inside a physical ceramic developing tray and switch cleanly across four frontend design systems without changing a byte of backend code.

The mood is tactile, workshop-mechanical, and direct: grease-pencil Permanent Marker headlines mark the hero only, condensed uppercase Oswald titles name bands and package roles, Chakra Petch digits count exposure seconds and ledger numbers, Source Sans 3 carries calm technical prose, and Chivo Mono renders every command, wire payload, and control label. Copy stays mechanism-forward and always refers to the ecosystem as **A2UI.NET** (see `PRODUCT.md`).

The system rejects centered SaaS heroes over static screenshots, decorative eyebrow kickers above section headings, and multi-column feature card grids. The first viewport is an asymmetric darkroom bay (pitch left, interactive developing bay right), and the live four-stage developing tray is the proof.

**Key Characteristics:**
- Darkroom-to-paper rhythm: Safelight Bay (`room-deep`) → Enamel Fiber Paper ledger (`enamel-paper` with fiber grain texture and 48px ruling) → Darkroom Bench (`room-deep`), separated by crisp 2px horizontal borders.
- Physical tray materiality: the developing bay houses a textured ceramic enamel tray (`enamel-tray.jpg`) where the sample print transitions visually across Expose, Bath 1, Bath 2, and Fixed states.
- Five typographic voices with strict jobs: grease-pencil display (`Permanent Marker`), condensed structural heads (`Oswald`), digital timer digits (`Chakra Petch`), reading prose (`Source Sans 3`), and wire/control telemetry (`Chivo Mono`).
- Single-hue amber lighting: warm safelight amber (`#ffb000`) drives darkroom focus, active stages, and primary CTAs, shifting to high-contrast amber ink (`#8a4b00`) on light fiber paper.
- Docs theme parity: Starlight documentation shares the exact token set across Dark ("Safelight Bay") and Light ("Enamel Fiber Paper") modes with uniform 1px full-bordered callouts.

## Colors

A warm sepia-darkroom and fiber-paper neutral scale lit by a single amber safelight accent family; no secondary or tertiary brand hues appear in the site chrome.

### Primary
- **Safelight Amber** (`#ffb000`): Primary darkroom accent. Primary CTA fill and border, active exposure stage border, digital timer digits, active tab/chip borders, focus rings on dark, and active docs sidebar border.
- **Safelight Amber Bright** (`#ffc43d`): Primary CTA hover state fill and border.
- **Safelight Amber High** (`#ffd166`): High-luminance emphasis and link accent in dark docs mode.
- **Safelight Amber Tint** (`#e2a352`): Secondary instrument readout color on dark—brand badge text, spec strip keys, inactive stage step numbers, version table column headers, and Mermaid sequence connectors.
- **Safelight Amber Wash** (`#d68925`): Radial safelight glow source (`rgba(214, 137, 37, 0.24)` in hero, `0.14` in closing band), hero band bottom border, replay button border, and version badge border.
- **Amber Ink** (`#8a4b00`): Light-ground primary accent for Enamel Fiber Paper and light docs mode—package codes (`PKG 01`), `COPY` tags, hover borders, active docs borders, and focus rings on light.
- **Amber Ink Deep** (`#663600`): High-contrast dark amber emphasis in light docs mode.

### Neutral
- **Room Deep** (`#160f08`): Primary dark band ground, darkroom ink on light paper, and primary CTA label text.
- **Room Brown** (`#25180d`): Developing bay enclosure, quickstart plate, version table body, secondary CTA fill, pressed branch chip fill on paper, and dark docs surface.
- **Room Elevated** (`#322112`): Active tab/stage/skin button background, table headers, secondary CTA hover fill, and elevated dark docs surfaces.
- **Room Well** (`#0e0a06`): Recessed housings—timer unit, inactive stage buttons, operations code pane, quickstart `<pre>` body, and dark scrollbar tracks.
- **Room Rule** (`#4a321b`): 1px structural borders inside darkroom plates, masthead bottom border, and dark docs borders.
- **Room Frame** (`#6a4724`): Outer 1px frame of the developing bay, quickstart housing, secondary CTA, and dark scrollbar thumbs.
- **Enamel Paper** (`#f6f1e6`): Band 2 paper ground, light docs background, and primary body/headline ink on dark grounds.
- **Paper Bright** (`#fbf8f1`): Package ledger row background (`rgba(251, 248, 241, 0.72)`), branch filter chip fill, and light docs card surface.
- **Paper Well** (`#eae1cf`): Recessed `dotnet add package` command wells, inline code chips on paper, and light docs elevated headers.
- **Paper Rule** (`#d3c5ad`): 1px row dividers, chip borders, and light docs surface borders.
- **Muted on Dark** (`#dbc6a4`): Secondary prose, captions, inactive nav/tab labels, and footer text on darkroom surfaces.
- **Muted on Light** (`#56422d`): Secondary descriptions, package target metadata, and muted docs text on fiber paper.

### Named Rules
**The Safelight Restraint Rule.** Safelight Amber (`#ffb000`) marks live actions, active selections, timer readouts, and focus rings—never large section backgrounds or decorative strips.

**The Two Ambers Rule.** Bright Safelight Amber (`#ffb000`) and Amber Tint (`#e2a352`) live on darkroom brown; Amber Ink (`#8a4b00`) and Amber Ink Deep (`#663600`) live on enamel fiber paper. Never set bright amber text on light paper.

**The Three-Band Ground Rule.** The landing page alternates `room-deep` → `enamel-paper` → `room-deep`, separated by solid 2px borders (`safelight-amber-wash` after the hero bay, `room-brown` after the paper ledger). Do not introduce unruled extra grounds.

## Typography

**Display Font:** Permanent Marker (weight 400, with Oswald and sans-serif fallback)
**Headline / Title Font:** Oswald (weights 500–700, with sans-serif fallback)
**Timer Font:** Chakra Petch (weights 600–700, with monospace fallback)
**Body Font:** Source Sans 3 Variable (with sans-serif fallback)
**Label / Mono Font:** Chivo Mono Variable (with monospace fallback)

**Character:** Grease-pencil energy in the single hero hook gives way immediately to tight, condensed uppercase Oswald headers, crisp digital-timer numerals in Chakra Petch, calm Source Sans 3 reading prose, and tabular Chivo Mono instrumentation.

### Hierarchy
- **Display** (Permanent Marker 400, `clamp(2.35rem, 4.35vw, 4.1rem)`, `0.98` line-height, `-0.01em` tracking): Landing hero `h1` only (`max-width: 11.5ch`), expressing grease-pencil darkroom markup.
- **Headline** (Oswald 700, `clamp(1.9rem, 3.2vw, 2.7rem)`, `1.04` line-height, `0.01em` tracking, uppercase): Band 2 and Band 3 section titles; Starlight docs `h1` (`clamp(2.05rem, 3.1vw, 2.6rem)`, `1.12` line-height, uppercase) and `h2`/`h3`/`h4` (weight 600, `1.28–1.32` line-height).
- **Title** (Oswald 700, `1.18rem`–`1.28rem`, `0.01em`–`0.03em` tracking): Package role headings (`1.18rem`), site wordmark (`1.24rem`–`1.28rem`), and exposure stage names (`0.94rem`, weight 600, uppercase).
- **Timer** (Chakra Petch 700, `1.45rem` in timer readout, `1rem` in version numbers, `0.78rem` in `PKG 01` codes, `1` line-height, `0.05em` tracking): Digital clock counters and primary index numerals.
- **Body** (Source Sans 3 400, `1rem`–`1.08rem`, `1.52–1.58` line-height): Hero lead (`42ch` max), section descriptions (`48ch` max), and package explanations; Starlight docs reading column at `1.04rem` / `1.68` inside `46rem` content width.
- **Label** (Chivo Mono 600–700, `0.64rem`–`0.84rem`, `0.03em–0.04em` tracking, uppercase for buttons, nav, table heads, spec keys): Interactive controls, tabs, filter chips, status readouts, and section badges.
- **Code** (Chivo Mono 400, `0.72rem`–`0.8rem`, `1.44–1.6` line-height): Operations wire stream, quickstart snippets, `dotnet add` command wells, and inline code.

### Named Rules
**The Five-Voice Darkroom Rule.** Permanent Marker appears strictly once on the landing hero `h1`; Oswald frames sections and titles; Chakra Petch marks timer/index numerals; Source Sans 3 carries prose; Chivo Mono runs every control and code line.

**The Tabular Instrument Rule.** Every timer readout, package code, target runtime, version badge, and docs table cell enforces `font-variant-numeric: tabular-nums` so columns and digits stay locked during live stage transitions.

## Layout

All landing bands share a centered `84rem` max-width container with responsive horizontal padding (`1rem` mobile, `1.5rem` at `≥48rem`). Band 1 opens as an asymmetric two-column darkroom bay at `≥66rem` (`0.78fr` pitch / `1.22fr` developing bay, `2.4rem` gap). Below `66rem`, `.dr-hero-pitch` uses `display: contents` so the visual stack flows naturally: headline/lead (`order: 1`), CTA cluster (`order: 2`), interactive developing bay (`order: 3`), and 3-column spec strip (`order: 4`). Inside the bay, the timer unit and 4-step exposure strip sit above a split bench (`1.06fr` operations stream / `0.94fr` ceramic tray at `≥54rem`).

Band 2 (Enamel Fiber Paper) stacks filter chips above a ruled 3-column ledger at `≥60rem` (`16rem` package ID / `1fr` role prose / `24.5rem` copy command & guide link), collapsing to a single column on narrow screens. Band 3 pairs the protocol version matrix with the quickstart housing at `≥64rem` (`0.95fr` / `1.05fr`, `2.25rem` gap); below `42rem`, the version table transforms into a 2-column card-row grid with hidden `<thead>`. Starlight docs use a `3.85rem` header, `46rem` centered reading column, sidebar border hairlines, and side controls revealed at `50rem` and `64rem`.

### Named Rules
**The 48px Fiber Ruling Rule.** The Enamel Fiber Paper band layers a `48px` horizontal ruling (`rgba(75, 46, 7, 0.045)` at `47px–48px`) over the `420px × 420px` tiled fiber-paper grain texture (`fiber-paper-grain.jpg`) as ambient ground texture, never as a layout grid constraint.

**The Single-Scroll Proof Rule.** Keep the primary pitch, CTA, spec strip, and full interactive developing bay visible within the `1440×900` desktop first viewport without pushing the tray below the fold.

## Elevation & Depth

A hybrid model: the site architecture is **flat and tonal** using stepped room/paper grounds and 1px hairline borders, while **darkroom hardware shadows** ground only the physical developing bay enclosure, ceramic enamel tray, and floating developing print card. Ledger rows, version tables, quickstart housings, and Starlight docs panels carry zero box-shadows.

### Shadow Vocabulary
- **Bay Enclosure** (`box-shadow: 0 18px 40px rgba(0, 0, 0, 0.45)`): Grounds the primary `.dr-bay` instrument housing against the safelight hero wall.
- **Ceramic Enamel Tray** (`box-shadow: 0 12px 26px rgba(0, 0, 0, 0.5)`): Recesses/seats the physical `enamel-tray.jpg` bezel inside the bench.
- **Developing Print Card** (`box-shadow: 0 6px 18px rgba(22, 15, 8, 0.28), 0 1px 4px rgba(22, 15, 8, 0.18)`): Floats the wet paper print inside the enamel tray; Stage 03 (`Bath 2`) adds `inset 0 0 0 1px rgba(255, 176, 0, 0.22)` as a safelight rim check.

### Named Rules
**The Grounded Hardware Rule.** Only the developing bay hardware and the floating print card inside the tray cast drop shadows; all tabular, ledger, button, and documentation surfaces rely strictly on tonal contrast and 1px/2px borders.

**The Uniform Border Callout Rule.** Documentation callouts (`.starlight-aside`) override Starlight's thick left accent stripe to use a uniform `1px` full perimeter border (`border-inline-start-width: 1px`) matching darkroom frame discipline.

## Shapes

Sharp, precision darkroom hardware corners across three tight radii: `2px` (`xs`) for micro-controls, inline code, nav links, badges, mini-tabs, stage tabs, skin switchers, branch chips, and command wells; `4px` (`sm`) for primary/secondary buttons, timer housing, operations pane, docs sidebar active links, asides, and Mermaid frames; and `6px` (`md`) for outer hardware enclosures (`.dr-bay`, `.dr-tray-bezel`, `.dr-qs-plate`). Borders are `1px` solid at rest and step up to `2px` (`safelight-amber`) on primary CTAs, active exposure stage tabs, and keyboard `:focus-visible` outlines (`2px` offset).

*Boundary for Tray Demo Skins:* Inside `.dr-print-card`, the four switchable renderer skins intentionally adopt external design-system geometry (`10px`/`999px` for A2UI, `8px`/`6px` for `shadcn/ui`, `18px`/`999px` for Material 3, and `0`/`2px` for BYOC). Those radii belong solely to the live demo payload and never leak into the site chrome.

## Components

Tactile darkroom hardware controls with crisp 140–150ms transitions on `cubic-bezier(0.16, 1, 0.3, 1)` and complete `prefers-reduced-motion` collapse (`0.01ms`).

### Buttons
- **Shape:** `4px` (`--dr-radius-sm`), Chivo Mono uppercase labels (`0.82rem–0.84rem`, `0.03em–0.04em` tracking).
- **Primary ("Get started →"):** Safelight Amber (`#ffb000`) fill and `2px` border, Room Deep (`#160f08`) bold text, `12px 21px` (`0.78rem 1.3rem`) padding.
- **Hover / Focus:** Shifts to Safelight Amber Bright (`#ffc43d`) with `translateY(-1px)` over `140ms`; focus uses `2px` solid amber outline (`2px` offset).
- **Secondary ("Explore 9 guides"):** Room Brown (`#25180d`) fill, `1px` Room Frame (`#6a4724`) border, Enamel Paper text, `12px 18px` (`0.78rem 1.1rem`) padding; hover shifts border to `#ffb000` and fill to Room Elevated (`#322112`).

### Developing Bay & Exposure Sequence (signature)
A Room Brown (`#25180d`) hardware enclosure (`6px` radius, `1px` Room Frame border) containing a dark Room Well (`#0e0a06`) digital timer (`Chakra Petch` `1.45rem` digits + verb + amber-bordered Replay button) alongside a 4-tab roving-tabindex exposure strip (`01 C# Agent`, `02 Data Model`, `03 Components`, `04 Rendered UI`). Each stage tab carries a `14×6px` chemical tone swatch (`#3a352f` → `#8b6a3b` → `#d69d46` → `#f6f1e6`). Selecting a stage highlights matching lines in the operations pane (`rgba(255, 176, 0, 0.14)` active band, `0.36` opacity pending lines) and updates the tray state.

### Ceramic Enamel Tray & Design-System Switcher (signature)
A physical bezel backed by `enamel-tray.jpg` (`6px` radius, `2.25rem 1.95rem 1.95rem` padding) holding translucent warm-paper tray headers/logs (`rgba(246, 236, 214, 0.72)`) and the developing `.dr-print-card`. Stages `01` and `02` render latent dashed wireframes (`#d8ccb4` / `#ece1cb`) with disabled action buttons; `03` and `04` lock in full controls. Below the tray, four mono skin buttons (`A2UI`, `shadcn/ui`, `Material 3`, `BYOC` with inline brand SVGs) redraw the card in place while displaying `0 BYTES CHANGED` in the operations toolbar.

### Operations Stream Pane & Mini-Tabs
Room Well (`#0e0a06`) code container (`4px` radius, `1px` Room Rule border) with a `#1a1109` toolbar, four mini-tabs (`Express`, `v1.0 JSON`, `C# Agent`, `Retry`), an amber proof readout, scrollable `0.72rem` mono lines, and a `#160f08` hairline-topped stage caption.

### Chips and Filters
- **Style:** `branch-chip` uses Paper Bright (`#fbf8f1`) fill, `1px` Paper Rule (`#d3c5ad`) border, `2px` radius, `0.45rem 0.88rem` padding, Chivo Mono 600 (`0.78rem`).
- **State:** Hover shifts border to Amber Ink (`#8a4b00`); `[aria-pressed='true']` inverts to Room Brown (`#25180d`) fill with Safelight Amber (`#ffb000`) text.

### Package Ledger (signature)
Full-width ruled rows (`1px` Room Deep top border, `1px` Paper Rule bottom dividers) on translucent Paper Bright (`rgba(251, 248, 241, 0.72)`), lifting to `#ffffff` on hover. Left column stacks Chakra Petch `PKG 01` code (`#8a4b00`), bold mono package ID, and target runtime; center column carries Oswald `1.18rem` role title and Source Sans 3 description; right column provides a full-width Paper Well (`#eae1cf`) `COPY` command button and underlined mono guide link.

### Tables and Version Matrix
Room Brown (`#25180d`) table inside `1px` Room Rule (`#4a321b`) border; headers in Room Elevated (`#322112`) with Safelight Amber Tint (`#e2a352`) uppercase mono text; version numbers in Chakra Petch bold; recommendation tags in `#3a2307` fill, `#ffb000` text, and `1px` Safelight Wash (`#d68925`) border (`2px` radius). Docs tables mirror this structure using `--dr-doc-*` tokens across dark and light themes.

### Quickstart Housing
Room Brown (`#25180d`) container (`6px` radius, `1px` Room Frame border) with a Room Elevated tablist bar (`01 · Install SDK`, `02 · Wire UseA2ui`, `03 · Host AG-UI SSE`; active tab drops to Room Well with amber border), a Room Well `COPY SNIPPET` button, a Room Well `<pre>` body, and a hairline-topped note row ending in the primary CTA.

### Navigation
Landing masthead: sticky `rgba(17, 11, 5, 0.96)` bar (`3.4rem` mobile / `3.85rem` desktop) with `1px` Room Rule bottom hairline, inline A2UI amber mark + Oswald wordmark + `.NET 10 · V0.8–V1.0` badge, and uppercase mono nav links. Starlight docs header reuses the same lockup with a `DOCS · V1.0` section badge, Pagefind search modal, theme selector, and mono GitHub pill; sidebar active items take a full `1px` amber border on `--dr-doc-surface`.

### Docs Callouts and Sequence Schematics
Asides use uniform `1px` borders (`4px` radius, `--dr-doc-surface`). Mermaid blocks transform via `remarkDarkroomMermaid` into `.dr-mermaid-frame` plates with an elevated mono header bar (`SEQUENCE SCHEMATIC` in accent + `A2UI.NET FLOW`) and theme-reactive SVG diagrams in darkroom amber or fiber-paper sepia.

## Do's and Don'ts

### Do:
- **Do** preserve the three-band darkroom → enamel fiber paper → darkroom rhythm with solid `2px` band separators (`#d68925` and `#25180d`).
- **Do** reserve `Permanent Marker` strictly for the landing hero `h1`, and keep band/docs headings in uppercase `Oswald`.
- **Do** keep the interactive 4-stage developing sequence and ceramic tray skin switcher as the hero proof instead of static screenshots.
- **Do** use `Chakra Petch` and `font-variant-numeric: tabular-nums` on timers, `PKG` codes, version columns, and telemetry badges.
- **Do** pair bright Safelight Amber (`#ffb000`) with darkroom surfaces and Amber Ink (`#8a4b00`) with fiber paper and light docs surfaces.
- **Do** keep hardware shadows strictly confined to `.dr-bay`, `.dr-tray-bezel`, and `.dr-print-card`, leaving all other surfaces flat and border-structured.
- **Do** enforce uniform `1px` full borders on `.starlight-aside` callouts and `2px` amber focus rings (`2px` offset) with `0.01ms` `prefers-reduced-motion` collapse.

### Don't:
- **Don't** add decorative eyebrow kickers above hero or band headings, or replace the asymmetric bay with a centered SaaS hero or feature card grid.
- **Don't** use bright `#ffb000` amber text on `#f6f1e6` fiber paper or light docs mode (fails legibility/contrast).
- **Don't** apply large rounded pills (`>6px`) to darkroom chrome, chips, or buttons; larger radii inside `.dr-print-card` belong strictly to the simulated demo skins.
- **Don't** add box-shadows to package ledger rows, quickstart plates, version tables, or docs callouts.
- **Don't** use glyph icons; render brand marks and UI arrows via inline SVGs.
- **Don't** introduce cool slate/teal/vermilion accents or restyle the Playground's Glass Workbench into this darkroom system.
