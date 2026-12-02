---
name: A2UI.NET Public Site
description: The Signal Atlas — a telecommunications calibration sheet that makes the A2UI protocol route inspectable from .NET agent call to rendered surface.
colors:
  slate-navy: "#071827"
  slate-plate: "#0b2135"
  slate-elevated: "#102c44"
  slate-well: "#05121e"
  slate-rule: "#1e3d58"
  slate-frame: "#2b4f6e"
  calibration-ivory: "#f3f0e6"
  ivory-paper: "#faf8f2"
  ivory-well: "#e7e2d3"
  ivory-rule: "#cbc3af"
  signal-teal: "#19bda5"
  signal-teal-high: "#7ef0de"
  signal-teal-ink: "#055c4f"
  pulse-vermilion: "#e84e2a"
  vermilion-glow: "#ff9d87"
  vermilion-ink: "#a32a0e"
  muted-on-dark: "#a6bdd0"
  muted-on-light: "#30475a"
typography:
  display:
    fontFamily: "'Barlow Semi Condensed', ui-sans-serif, system-ui, sans-serif"
    fontSize: "5.6rem"
    fontWeight: 700
    lineHeight: 0.88
    letterSpacing: "-0.02em"
  headline:
    fontFamily: "'Barlow Semi Condensed', ui-sans-serif, system-ui, sans-serif"
    fontSize: "2.65rem"
    fontWeight: 700
    lineHeight: 1.02
    letterSpacing: "-0.01em"
  title:
    fontFamily: "'Barlow Semi Condensed', ui-sans-serif, system-ui, sans-serif"
    fontSize: "1.15rem"
    fontWeight: 700
    lineHeight: 1.3
  body:
    fontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif"
    fontSize: "1rem"
    fontWeight: 400
    lineHeight: 1.55
  docs-body:
    fontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif"
    fontSize: "1.04rem"
    fontWeight: 400
    lineHeight: 1.68
  label:
    fontFamily: "'Chivo Mono Variable', 'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace"
    fontSize: "0.75rem"
    fontWeight: 600
    lineHeight: 1.4
    letterSpacing: "0.03em"
  telemetry:
    fontFamily: "'Chivo Mono Variable', 'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace"
    fontSize: "0.76rem"
    fontWeight: 400
    lineHeight: 1.55
rounded:
  xs: "2px"
  sm: "4px"
spacing:
  ruling: "48px"
  xs: "6px"
  sm: "10px"
  md: "16px"
  lg: "24px"
  xl: "38px"
  band: "56px"
components:
  button-primary:
    backgroundColor: "{colors.calibration-ivory}"
    textColor: "{colors.slate-navy}"
    typography: "{typography.label}"
    rounded: "{rounded.xs}"
    padding: "14px 22px"
  button-primary-hover:
    backgroundColor: "{colors.signal-teal}"
    textColor: "{colors.slate-navy}"
  button-secondary:
    backgroundColor: "{colors.slate-plate}"
    textColor: "{colors.calibration-ivory}"
    typography: "{typography.label}"
    rounded: "{rounded.xs}"
    padding: "14px 18px"
  button-secondary-hover:
    backgroundColor: "{colors.slate-elevated}"
  route-plate:
    backgroundColor: "{colors.slate-plate}"
    textColor: "{colors.calibration-ivory}"
    rounded: "{rounded.sm}"
    padding: "18px 20px"
  station-button:
    backgroundColor: "{colors.slate-well}"
    textColor: "{colors.calibration-ivory}"
    rounded: "{rounded.xs}"
    padding: "10px 12px"
  station-button-active:
    backgroundColor: "{colors.slate-elevated}"
    textColor: "{colors.calibration-ivory}"
  skin-button:
    backgroundColor: "{colors.slate-plate}"
    textColor: "{colors.muted-on-dark}"
    typography: "{typography.label}"
    rounded: "{rounded.xs}"
    padding: "5px 9px"
  skin-button-pressed:
    backgroundColor: "{colors.slate-elevated}"
    textColor: "{colors.calibration-ivory}"
  branch-chip:
    backgroundColor: "{colors.ivory-paper}"
    textColor: "{colors.slate-navy}"
    typography: "{typography.label}"
    rounded: "{rounded.xs}"
    padding: "7px 14px"
  branch-chip-pressed:
    backgroundColor: "{colors.slate-navy}"
    textColor: "{colors.calibration-ivory}"
  package-row:
    backgroundColor: "{colors.ivory-paper}"
    textColor: "{colors.slate-navy}"
    padding: "19px 18px"
  copy-command:
    backgroundColor: "{colors.ivory-well}"
    textColor: "{colors.slate-navy}"
    typography: "{typography.telemetry}"
    rounded: "{rounded.xs}"
    padding: "8px 11px"
  version-table-head:
    backgroundColor: "{colors.slate-elevated}"
    textColor: "{colors.muted-on-dark}"
    typography: "{typography.label}"
    padding: "11px 14px"
  quickstart-plate:
    backgroundColor: "{colors.slate-plate}"
    textColor: "{colors.calibration-ivory}"
    rounded: "{rounded.sm}"
  docs-sidebar-current:
    backgroundColor: "{colors.slate-plate}"
    textColor: "{colors.calibration-ivory}"
    rounded: "{rounded.sm}"
    padding: "7px 10px"
---

# Design System: A2UI.NET Public Site

Scope: the public site in `site/` (landing page plus Starlight documentation chrome). The Playground app carries its own separate system and is not governed here.

## Overview

**Creative North Star: "The Signal Atlas"**

The site is a telecommunications calibration sheet and fault-isolation route atlas: a protocol route you can put a probe on. Deep Slate Navy plates and warm Calibration Ivory paper are ruled by 48px horizontal test lines, framed in 1px hairlines, and pinned at the corners with registration marks. Everything that speaks as an instrument (station codes, versions, package IDs, commands, table heads) speaks in monospace telemetry; everything that names a plate speaks in tight, uppercase, condensed display type; everything that explains reads in a plain humanist sans. Signal Teal traces what is live and what is interactive; Pulse Vermilion marks the one station currently under inspection.

The mood is exact, dry, and instrumented, with density close to a technical drawing: small type, tight leading in headlines, generous ruled whitespace between bands. The page rhythm is navy plate, ivory plate, navy plate; the transition between plates is a 2px solid rule in the opposite plate color. Voice is mechanism-forward: the surface shows the wire, the operations, and the commands rather than describing benefits. The product name is always written "A2UI.NET" (see PRODUCT.md).

The system refuses the centered SaaS hero over a static screenshot and the card grid. The first viewport is an asymmetric plate (pitch left, interactive route right), and the live route is the proof.

**Key Characteristics:**
- Ruled field: a 48px horizontal ruling on every landing band, in the plate's own ink at 7–10% strength.
- Hairline frames and 2px registration corners instead of shadows or fills for structure.
- Three typographic voices with fixed jobs: condensed display, humanist reading sans, tabular mono telemetry.
- One live accent per state: teal for trace and interaction, vermilion for the single inspected station.
- Docs inherit the same tokens in dark (Deep Slate Calibration) and light (Calibration Ivory Paper) themes.

## Colors

A two-ground palette (slate navy and warm ivory) with a cool teal trace and a hot vermilion node; the accents are rare and always carry meaning.

### Primary
- **Signal Teal** (#19bda5): the active trace. Connectors between stations, focus rings, selected-tab and pressed-chip borders, telemetry values (hash pill, event log, copy tags on dark), docs accent. On dark only.
- **Signal Teal High** (#7ef0de): docs accent-high on dark (link hover, emphasis).
- **Signal Teal Ink** (#055c4f): the same trace on ivory paper. Package codes, copy tags, link hover, focus ring and docs accent in light theme. Never use bright teal as text on ivory.

### Secondary
- **Pulse Vermilion** (#e84e2a): the inspected station node. The selected station's 2px border and its 6px dot; nothing else.
- **Vermilion Glow** (#ff9d87): the selected station's code text on its navy fill.
- **Vermilion Ink** (#a32a0e): plate coordinates ("PLATE 00N") on ivory and the docs station color in light theme.

### Neutral
- **Deep Slate Navy** (#071827): the page ground of dark bands, ink on ivory, and the text color of the primary button.
- **Slate Plate** (#0b2135): raised plate surface (route plate, quickstart, tables, secondary button, docs surfaces).
- **Slate Elevated** (#102c44): headers of plates, pressed/hover fills, inline code.
- **Slate Well** (#05121e): recessed wells for code panes, station buttons, scrollbar tracks.
- **Slate Rule** (#1e3d58): hairlines and internal dividers on navy.
- **Slate Frame** (#2b4f6e): the outer frame of the two primary interactive plates, scrollbar thumbs.
- **Calibration Ivory** (#f3f0e6): the paper ground, display type on navy, the primary CTA fill, registration marks on navy.
- **Ivory Paper** (#faf8f2): row and chip surfaces on the ivory band; docs surface in light theme.
- **Ivory Well** (#e7e2d3): recessed command wells on ivory; docs elevated in light theme.
- **Ivory Rule** (#cbc3af): hairlines on ivory.
- **Muted on Dark** (#a6bdd0): secondary text, labels and meta rows on navy; also the color of the navy ruling lines at low alpha.
- **Muted on Light** (#30475a): secondary text on ivory.

### Named Rules
**The Single Inspected Station Rule.** Pulse Vermilion marks exactly one thing per view: the station currently under inspection. It is never a button fill, a link color, or decoration.

**The Trace-or-Nothing Rule.** Signal Teal appears only where something is live, selected, focused, or copyable. If a teal element has no state or action behind it, remove it.

**The Two Teals Rule.** Bright teal (#19bda5) lives on navy; teal ink (#055c4f) lives on ivory. Crossing them fails contrast.

**The Plate Rhythm Rule.** Landing bands alternate navy / ivory / navy, each closed by a 2px solid rule in the next plate's color. Do not introduce a fourth ground or gradient blends between bands.

## Typography

**Display Font:** Barlow Semi Condensed (weights 500/600/700 via @fontsource, with ui-sans-serif, system-ui fallback)
**Body Font:** Source Sans 3 Variable (with ui-sans-serif, system-ui fallback)
**Label/Mono Font:** Chivo Mono Variable (with ui-monospace, SFMono-Regular, Consolas fallback)

**Character:** A condensed engineering-drawing header face over a quiet humanist reading sans, with a wide-set mono for everything measured. The contrast between the tight uppercase plate titles and the open mono telemetry is the signature.

### Hierarchy
- **Display** (700, clamp(2.15rem, 5.7vw, 5.6rem) ≈ 90px at desktop, 0.88, -0.02em, uppercase): the landing hero headline only.
- **Headline** (700, clamp(1.85rem, 3.2vw, 2.65rem), 1.02, -0.01em, uppercase): plate section titles on the ivory and closing bands. Docs h1 uses the same face at 700, 1.15 line height, clamp(2.05rem, 3.1vw, 2.6rem); docs h2/h3 at 600.
- **Title** (700, 1.15rem, ~1.3): package role lines; station names at 1.04rem; brand wordmark at 1.22–1.25rem with 0.02em tracking.
- **Body** (400, 1rem, 1.55): section descriptions and package prose in Source Sans 3, capped at 44–48ch where set in a description slot; docs reading column is 1.04rem / 1.68 inside a 46rem content width.
- **Label** (Chivo Mono 600, 0.75–0.8rem, 0.03–0.04em, uppercase for buttons, nav, table heads, spec keys): all instrument labels, buttons, tabs, chips, plate meta rows, station codes. Tabular numerals are on for codes, versions, and package IDs.
- **Telemetry** (Chivo Mono 400, 0.75–0.82rem, 1.5–1.6): code panes, commands, payload lines, package targets.

### Named Rules
**The Three Voices Rule.** Display type names a plate, mono measures it, sans explains it. Never set prose in mono or labels in the display face (the one exception is the station name inside a station button, set in display type as a plate-sized title).

**The Tabular Telemetry Rule.** Any number a reader might compare (versions, station numbers, package codes, counts) is mono with tabular numerals.

## Layout

The landing page is a stack of full-bleed plates inside an 84rem container, each opened by a ruled plate meta row (coordinate on the left, spec on the right, 1px rule below). The first viewport is an asymmetric grid at ≥66rem: pitch column 0.76fr, interactive plate 1.24fr (≈ 38/62), 2.35rem gap; below that, the pitch dissolves so the live route plate follows the CTA immediately and the order becomes headline, CTA, route, spec strip. The ivory band uses a three-column package ledger at ≥60rem (16rem identity, flexible description, 22rem command) collapsing to one column. The closing band is a two-column grid at ≥64rem (0.95fr / 1.05fr) with the version matrix beside the quickstart plate; the matrix reflows into labeled rows at ≤42rem.

Spacing is rem-based and tight inside plates (0.35–0.85rem), open between bands (3.5rem vertical band padding). The 48px ruling is the vertical module for backgrounds; content is not forced onto it. Breakpoints observed: 36rem, 42rem (station rail with connectors), 44rem, 48rem (padding step-up), 54rem (inspection deck splits), 60rem, 64rem, 66rem (hero split). The docs frame uses Starlight's grid with a 3.85rem nav, a 46rem reading column, and side rails at 50rem/64rem.

### Named Rules
**The 48px Ruling Rule.** Every landing band carries the 48px horizontal ruling (1px line every 48px) in the band's own ink: Muted-on-Dark at 8–10% on navy, Slate Navy at 7% on ivory. The ruling is background texture only, never a border or divider.

## Elevation & Depth

Flat and tonal. There are no box-shadows anywhere: depth is expressed by stepping the plate color (navy ground → plate → elevated, with wells recessed darker), by 1px hairline frames, and by registration marks at plate corners. State changes shift border color, fill, or a 1px lift on the primary CTA; nothing glows or floats. The demo surface card is a single flat plane that is re-skinned, not layered.

### Named Rules
**The Flat Plate Rule.** Structure comes from hairlines, tonal steps, and corner marks. A shadow, glow, or blur on a site surface is a defect.

**The Registration Corner Rule.** The primary framed plates (route plate, package ledger, version matrix, quickstart plate) carry 9px, 2px-stroke L-shaped corner marks, positioned at the frame's edge (-1px): Calibration Ivory on navy, Slate Navy on ivory. They mark plates, not buttons or cards.

## Shapes

Instrument-sharp. Controls use a 2px radius, plate frames and doc containers use 4px, and the status dot is the only circle (6px). Frames are 1px hairlines; the selected station and the primary CTA use 2px borders. The corner mark (an L, not a rounded bracket) is the system's one recurring ornament. The four demo skins inside the surface stage carry the radii of the design systems they imitate (0 to 999px); that is demo content, not site shape language.

## Components

### Buttons
- **Shape:** squared (2px radius), 2px border on primary, 1px on secondary.
- **Primary ("Get started →"):** Calibration Ivory fill, Slate Navy text, Chivo Mono 700 uppercase 0.8–0.86rem, 0.04em tracking, padding ≈ 14px 22px at desktop.
- **Hover / Focus:** primary fill and border shift to Signal Teal with a 1px upward lift over 140ms (snap ease); focus is a 2px Signal Teal outline with 2px offset (teal ink on light theme).
- **Secondary ("Explore guides"):** Slate Plate fill, Slate Rule border, ivory mono text; hover raises to Slate Elevated with a teal border.

### Station Route (signature)
A three-button rail (`01 Agent` → `02 Operations` → `03 Surface`) joined by 2px teal connectors with chevron heads. Each station is a Slate Well button with a 6px dot, a mono code, a display-face name, and a mono sub-line (sub-line hides below 42rem). The selected station takes a 2px Pulse Vermilion border, a deeper navy fill, a vermilion dot, and Vermilion Glow code text. It is a roving-tabindex tablist; selecting a station swaps the wire pane and caption.

### Skin Switcher and Surface Stage (signature)
Four mono pill-rect buttons (A2UI, shadcn, Material 3, BYOC — the four renderer skins, not files), 1px Slate Rule border; pressed state is Slate Elevated with a Signal Teal border and ivory text. Choosing a skin redraws a single flat demo card in place (color, radius, border, badge, CTA), with a 180ms transition; a mono "sample payload / skin" tag and a teal event-log line report state.

### Wire Pane and Tabs
A Slate Well pane with a toolbar on translucent Slate Elevated; mini-tabs are transparent with a 1px transparent border, active gets a Slate Elevated fill and a teal border. Code is Chivo Mono 0.75–0.76rem, pre, scrolling on overflow, with a hairline-topped caption in Muted on Dark.

### Chips and Filters
`branch-chip`: Ivory Paper fill, Ivory Rule border, 2px radius, mono 600; pressed inverts to Slate Navy fill with ivory text.

### Package Ledger (signature)
Ruled rows on the ivory band, not cards: 1px Ivory Rule bottom borders on a 1px navy top rule, Ivory Paper at 88%, hover lifts to white. Each row has mono package code (teal ink) / name / target, a display-face role title with prose beneath, and a copy-command well (Ivory Well, 1px Ivory Rule, mono, teal-ink COPY tag) plus an underlined mono guide link.

### Tables and Version Matrix
Slate Plate table inside a 1px Slate Rule frame; header cells Slate Elevated, mono uppercase 0.76rem in Muted on Dark; version cells in bold mono; recommendation badges are teal-tinted (16% fill, 45% border) 2px-radius tags. Docs tables use the same logic on `--sa-doc-*` tokens.

### Quickstart Plate
Slate Plate frame (Slate Frame border, 4px radius) with an elevated tab bar (tablist of mono tabs; selected = navy fill + teal border), a teal "Copy snippet" mono button, a Slate Well code body, and a hairline-topped note row ending in the primary CTA.

### Navigation
Landing masthead: sticky, 96% opaque deep navy, hairline bottom border, brand lockup (teal mark, display-face wordmark, a mono coordinate tag at ≥48rem) and uppercase mono links; hover raises the link onto Slate Plate. Docs header uses the same brand lockup, a mono section badge (teal border when active), body-sans top links at ≥64rem, and a mono GitHub pill. Docs sidebar: mono uppercase group labels; the current page is a full 1px Signal Teal frame on a Slate Plate fill, never a side-tab.

### Docs Callouts and Diagrams
Asides are 4px-radius, hairline-framed plates on the docs surface. Mermaid diagrams sit in a framed plate with a mono header bar (diagram code in teal) and a centered stage. Code blocks (Expressive Code) use 4px radius and the mono/sans stacks above.

## Do's and Don'ts

### Do:
- **Do** keep the 48px ruling, hairline frames, and corner registration marks on every landing plate.
- **Do** keep the hero headline condensed, uppercase, ~90px at desktop, 0.88 line height, in Calibration Ivory on Deep Slate Navy.
- **Do** make the live three-station route and the skin switcher drive a single flat surface; interaction is the proof, not a screenshot.
- **Do** hold the navy / ivory / navy plate rhythm, closing each band with a 2px rule.
- **Do** use mono with tabular numerals for every code, version, and package ID.
- **Do** use Signal Teal Ink on ivory and Signal Teal on navy; use Pulse Vermilion only for the one inspected station.
- **Do** let focus rings be 2px teal with 2px offset, and honor `prefers-reduced-motion` (transitions collapse to ~0).
- **Do** keep transitions short (140–180ms) on `cubic-bezier(0.2, 0.9, 0.25, 1)`, limited to color, border, and a 1px lift.

### Don't:
- **Don't** center a hero over a static product screenshot or a grid of feature cards.
- **Don't** add eyebrows, kickers, cards, or gradients to plate headers; a plate opens with its ruled coordinate strip and its title, nothing in between.
- **Don't** use shadows, glows, blur, or glass on site surfaces.
- **Don't** use glyph icons; the brand mark is inline SVG.
- **Don't** set body prose in mono or in the display face, and don't swap in a different display face.
- **Don't** use vermilion or bright teal as a decorative fill, or bright teal as text on ivory.
- **Don't** round plate or control corners beyond 4px; the demo skins' radii belong to the skins only.
- **Don't** restyle the Playground's Glass Workbench into this system, or the reverse.
