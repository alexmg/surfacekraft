---
name: Surfacekraft Public Site
description: Obsidian Signal Compiler Workbench — a dark-ground 3-rail compiler workbench for A2UI (v0.8–v1.0), Open Intelligent UI, and MCP Apps (SEP-1865) across 12 .NET 10 packages and 13 documentation guides.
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

<!-- impeccable:design-map -->
Name: Surfacekraft Public Site
Colors: primary: pure-white #ffffff; secondary: signal-indigo #6366f1; tertiary: signal-emerald #10b981; neutral: obsidian-ground #0b0e14; primary: signal-cyan #38bdf8; primary: doc-sky-ink #0369a1 (+19 more in the sidecar)
Fonts: Miranda Sans (display, headline, title); Source Sans 3 Variable (body); Chivo Mono Variable (label, code)
Spacing: xs 4px, sm 10px, md 16px, lg 24px, grid 26px, xl 40px, 2xl 60px
Radius: xs 4px, sm 6px, md 10px
North Star: "Obsidian Signal Compiler Workbench"
Rules:
- The Semantic Telemetry Rule. Cyan (`#38bdf8`), Indigo (`#6366f1` / `#818cf8`), and Emerald (`#10b981` / `#34d399`) exist exclusively to signify compilation stage, data pointers, component nodes, validation status, and focus rings—never decorative gradients, hero washes, or...
- The Dual-Mode Accent Contrast Rule. On dark workbench grounds, use `#38bdf8` cyan and `#818cf8` indigo; in Alabaster light docs mode (`[data-theme='light']`), shift `--sw-doc-accent` to `#0369a1` and `--sw-doc-accent-strong` to `#4338ca` so interactive links, code tokens, an...
- (+5 more)
Elevation:
- Workbench Shell: 0 24px 56px rgba(0, 0, 0, 0.55)
- Selected Pipeline Stage: 0 2px 10px rgba(8, 11, 16, 0.45)
- Floating Preview Card: 0 18px 38px rgba(4, 6, 12, 0.55), 0 2px 6px rgba(4, 6, 12, 0.35)
Don't:
- Don't add eyebrow kickers above hero or section headings, or replace the left-aligned pitch + 3-column workbench with a centered SaaS hero or marketing feature grid.
- Don't use raw `#38bdf8` cyan text on light Alabaster (`#f8fafc` / `#ffffff`) doc surfaces; use `#0369a1` instead.
- Don't let simulated skin radii (`18px` Material 3, `999px` pills, `0px` BYOC) inside `.sw-preview-card` leak out into workbench or site chrome (`4px` / `6px` / `10px`).
- Don't use glyph icons or external icon-font packages; render all brand marks, arrows, and controls as inline SVGs.
- Don't import unused fonts (such as `@fontsource/barlow-semi-condensed`) or introduce warm sepia/darkroom tokens into `site/`.
Map: site/
Map: samples/Surfacekraft.A2ui.Playground/ClientApp/DESIGN.md
Map: PRODUCT.md
Full: .impeccable/design-full.md (read a section when you need its detail)
