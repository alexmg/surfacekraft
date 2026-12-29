---
title: Fix Surfacekraft Documentation Site Critique Issues
status: done
created: 2026-12-30
summary: Align the Surfacekraft public site and ingested docs with the 3-protocol, 12-package SDK (A2UI, Open Intelligent UI, and MCP Apps / SEP-1865), fix mobile overflow and layout defects, make Mermaid diagrams and docs tables readable, and harden interactive feedback and accessibility.
---

# Fix Surfacekraft Documentation Site Critique Issues

Addresses all 26 findings (9 Fix first, 12 Worth fixing, 5 Polish) recorded in [2026-12-29T14-53-07Z__src-pages-index-astro.md](../../site/.impeccable/critique/2026-12-29T14-53-07Z__src-pages-index-astro.md) (`21/40`, `acceptable`).

**Scope:** `site/`, `docs/*.md` (ingested directly into Starlight), and stale product/distribution references in `PRODUCT.md`. Leave `src/`, `tests/`, `samples/`, and `Surfacekraft.slnx` untouched.

> **Verification baseline:** Every phase should finish with `pnpm --dir site build` exiting `0` (15 HTML routes + Pagefind index). UI/layout phases also verify desktop (`1440×900`) and mobile (`390×844`) renders plus `impeccable detect --json` / `impeccable measure align` and zero horizontal overflow.

---

## Phase 1 — Reconcile Facts, Navigation, Metadata & Chrome

Eliminates factual contradictions and updates docs chrome so Open Intelligent UI and MCP Apps (SEP-1865) are first-class alongside A2UI across every page.

- [x] **Reconcile stale package counts, guide counts, and NuGet.org status (`F9`):**
  - `docs/hosting-agui-and-copilotkit.md:3`: Change `"two ASP.NET Core hosting libraries"` to `"four"` and list `Surfacekraft.IntelligentUi.Hosting.AgUi` and `Surfacekraft.McpApps.Hosting.AgUi` (with brief links to their guides) alongside `A2ui.Hosting.AgUi` and `A2ui.Hosting.CopilotKit`.
  - `site/src/pages/index.astro:534`: Replace `"Staging NuGet feed & local pack setup are documented in Getting Started."` with NuGet.org `--prerelease` guidance matching commit `2fb649c` / `docs/getting-started.md:16`.
  - `site/README.md:5`: Change `"All ten documentation guides"` to `"All 13 documentation guides"`.
  - `PRODUCT.md:50`: Update the staging GitHub Packages feed note to reflect public NuGet.org (`--prerelease`) publishing (leaving any remaining open questions accurate).
  - `docs/getting-started.md:343-350`: Add links to `Supported Protocols`, `Open Intelligent UI`, and `MCP Apps` in **Next Steps** (matching samples `07`–`09`).
- [x] **Update Starlight chrome, colophon, and site metadata (`F8`):**
  - `site/src/components/starlight/Header.astro:24-35`: Change `DOCS · V1.0` to `DOCS`, and add `Protocols` (`/docs/supported-protocols/`) to top nav links (`Overview | Protocols | Get Started | Playground`).
  - `site/src/components/starlight/Footer.astro:9`: Update colophon to credit A2UI (`a2ui.org`), Open Intelligent UI, and MCP Apps (SEP-1865).
  - `site/astro.config.mjs:19-20`: Expand Starlight `description` to include Open Intelligent UI and MCP Apps (SEP-1865).
  - `site/src/pages/index.astro:555`: Update landing footer colophon to credit all three protocols.
- [x] **Reorganize docs sidebar and sync `docs/README.md` (`F6`):**
  - Split `site/astro.config.mjs:50-80` into ≤4-item protocol-aligned groups:
    1. **Start & Architecture:** `00 · Overview & Packages`, `01 · Supported Protocols`, `02 · Getting Started`, `03 · Core Concepts & Formats`
    2. **A2UI SDK & Authoring:** `04 · Catalogs, Validation & Macros`, `05 · C# Builders & Source Generator`, `06 · Microsoft.Extensions.AI`
    3. **Protocols & Hosting:** `07 · Hosting: AG-UI & CopilotKit`, `08 · Open Intelligent UI`, `09 · MCP Apps`
    4. **Agents & Operations:** `10 · Agents, A2A, Skills & RPC`, `11 · Observability & Errors`, `12 · Playground & Providers`
  - Update `docs/README.md:69-83` Documentation Map (and `station` values in `site/src/content.config.ts`) to match the exact same numbering and order.
- [x] **Shorten oversized doc H1s and stabilize deep anchors (`F12`, `F23`):**
  - `docs/intelligent-ui.md:1` & `docs/mcp-apps.md:1`: Shorten H1 titles to `Open Intelligent UI` and `MCP Apps`; move the package names (`Surfacekraft.IntelligentUi`, `Surfacekraft.IntelligentUi.Hosting.AgUi`, `Surfacekraft.McpApps`, `Surfacekraft.McpApps.Hosting.AgUi`) into a clean subtitle/badge line right below the H1 (prevents the orphaned `i)` line break).
  - `site/src/data/compilation-sequence.ts:575,603,631`: Point package card `guideHref` links to stable top-level guide slugs or explicit custom heading IDs in `docs/*.md` instead of brittle punctuation-encoded auto-slugs.
  - Add a lightweight link/anchor verification script (or npm script in `site/package.json`) checking all internal routes and `#hash` anchors in `site/dist/`. *(Added `site/scripts/check-links.mjs` as `pnpm --dir site check:links`.)*
- [x] **Remove unused font dependency (`F22`):**
  - Remove `@fontsource/barlow-semi-condensed` from `site/package.json:15` and regenerate `site/pnpm-lock.yaml`.

---

## Phase 2 — Fix Critical Mobile Overflow, Docs Readability & Mermaid Diagrams

Fixes layout defects that break reading on phones and wide tables/diagrams on desktop.

- [x] **Fix 117px mobile horizontal overflow on `/` (`F3`):**
  - `site/src/styles/landing.css:1170-1193`: Change `.sw-pkg-grid` from `grid-template-columns: 1fr` to `minmax(0, 1fr)` and add `min-width: 0` on `.sw-pkg-card` (and `.sw-copy-cmd`) so long package names wrap/scroll internally instead of forcing the viewport to `507px` at `390×844`.
- [x] **Fix alignment offsets & typography scale on `/` (`F10`, `F20`, `F21`):**
  - `site/src/styles/landing.css:62-78,192-206`: Apply horizontal outer padding consistently on `.sw-masthead-inner` and `.sw-hero-band` so the brand badge and `#hero-heading` share the same left edge at `1440px` (fixes 24px offset).
  - `site/src/styles/landing.css:1456,1511`: Match `.sw-qs-bar` and `.sw-qs-pre` horizontal padding (fixes 3.2px stair-step between active Quickstart tab and code text).
  - Raise all functional UI labels, buttons, and badges on `/` (`0.64–0.72rem` → `≥0.75rem` / `12px`): `.sw-pipeline-heading`, `#sw-pipeline-progress`, `#sw-bytes-metric`, `#sw-replay-label`, `#sw-card-badge`, `.sw-copy-tag`, `.sw-ver-badge`, `.sw-pkg-target`, and `.sw-stage-status`.
- [x] **Fix docs column width, table wrapping, prose measure, and heading code pills (`F7`, `F18`):**
  - `site/src/styles/signal-workbench.css:50`: Widen `--sl-content-width` (`50rem` — balanced to keep Starlight's right `On this page` TOC unclipped at `1440px`) while capping body prose/list paragraphs (`p, ul, ol` outside tables/code) at `max-width: 68ch` so prose stays inside 80 characters/line while tables and code blocks breathe.
  - `site/src/styles/signal-workbench.css:372-395`: Wrap overflowing Markdown tables in horizontal scroll containers with right-edge scroll fade cues, and apply `white-space: nowrap` to short code, enum, diagnostic (`IUI001`–`IUI007`, `MCPAPP001`–`MCPAPP005`), and package-name columns so tokens never shatter mid-word.
  - `site/src/styles/signal-workbench.css:354-370`: Soften `code` inside `h1–h4` (drop heavy box border/background padding) so inline symbols don't overpower heading typography.
- [x] **Fix Mermaid captions, sizing, edge pills, race condition, and error handling (`F5`, `F15`):**
  - `site/src/lib/mermaid-plugin.mjs:21`: Derive the frame caption from the diagram declaration (`flowchart`/`graph` → `ARCHITECTURE DIAGRAM` or `FLOW DIAGRAM`, `sequenceDiagram` → `SEQUENCE SCHEMATIC`) instead of hardcoding `SEQUENCE SCHEMATIC`. Add accessible `<title>` / `aria-label` metadata hooks.
  - `site/src/styles/signal-workbench.css:448-458`: Stop shrinking wide flowcharts to micro-text; allow horizontal scroll at readable font scale inside `.sw-mermaid-stage` (and optional click-to-expand overlay if needed), and add vertical padding + readable dark/light contrast to `.labelBkg` / edge labels.
  - `docs/README.md:20-35`: Group the 12 packages into `subgraph` clusters (`Shared`, `A2UI`, `Open Intelligent UI`, `MCP Apps`, `Agents & A2A`) with concise node labels so boxes don't break names mid-word.
  - `site/src/components/starlight/Footer.astro:14-89`: Guard `renderSignalDiagrams()` with an incrementing `renderToken` so rapid theme switches never overwrite newer SVGs with stale results. In `catch`, log the error and update `.sw-mermaid-status` to `RENDER FAILED — SOURCE SHOWN`.
- [x] **Align default color theme between `/` and `/docs/` (`F16`):**
  - Defaulted first-time `/docs/` visitors to `dark` via inline `localStorage` guard in `site/src/components/starlight/Head.astro` when `starlight-theme` is absent (`=== null`), keeping `Light` and `Auto` selectable in `ThemeSelect`.
- [x] **Fix mobile navigation, scroll cues, badge wrapping, and tap targets (`F17`, `F19`):**
  - `site/src/pages/index.astro:98-120` & `site/src/styles/landing.css:154-162`: Replace `display: none` hiding of `Packages`, `Quickstart`, `Playground`, and `GitHub` below `52rem` with a compact accessible disclosure menu (`<details>` or drawer button).
  - Add right-edge scroll fade masks on horizontally scrollable Express/Quickstart code panes and docs tables, keep `PKG NN` `white-space: nowrap`, prevent awkward wrapping of `SCHEMA VALID` and preview card title at `390px`, and raise coarse-pointer tap targets (`@media (pointer: coarse)`) to `min-height: 44px`. *(Stacked mobile comparison table layout can be considered alongside Phase 3/4 if desired.)*

---

## Phase 3 — Multi-Protocol Landing Page Experience & Interactive Hardening

Brings Open Intelligent UI and MCP Apps directly into the landing page proof, fixes broken/misleading interactive states, and improves package scanning.

- [x] **Upgrade hero heading, lead, and attribution note (`F1`, `F25`):**
  - `site/src/pages/index.astro`: Restored a concise multi-protocol `<h1>` thesis (`"Stream typed UI, widgets & MCP apps."`), removed inline `<code>` pills from `.sw-hero-lead`, and credited A2UI (`a2ui.org`), Open Intelligent UI, and MCP Apps (SEP-1865) in `.sw-hero-note`.
  - Renamed `Open Playground` to `Playground Guide` so it accurately describes its static docs destination, and differentiated the Band 3 CTA as `Read Getting Started`.
- [x] **Add protocol-rail switching to the interactive workbench (`F1`):**
  - `site/src/data/compilation-sequence.ts` & `site/src/pages/index.astro`: Added a keyboard-roving protocol-rail switcher (`A2UI Express` | `Intelligent UI` | `MCP Apps`) above the workbench showing each rail's defining pipeline and proof:
    - **A2UI Express:** Existing 3-stage `Expose` → `Bind` → `Hydrate` + `A2UI` / `shadcn/ui` / `Material 3` / `BYOC` skin switcher.
    - **Intelligent UI:** Progressive `generateSandboxedUi` streaming (`initialHeight` → `css + html` → `jsFunctions`), `IUI001`–`IUI007` guardrail view, and isolated sandbox preview (`Release Latency Widget`).
    - **MCP Apps:** Deterministic `_meta.ui.resourceUri` (`ui://demo/feature-flags.html`) activation, `tool-input-partial` → `tool-input` → `tool-result` bridge view, and `Feature Flag Console` preview.
- [x] **Expand Band 3 version matrix & Quickstart tabs (`F2`):**
  - `site/src/pages/index.astro` & `site/src/data/compilation-sequence.ts`: Added a 4-card protocol comparison strip (`A2UI`, `Open Intelligent UI`, `MCP Apps`, `Compare all three →`), updated the Band 3 heading to `"Three UI protocols. One modular .NET SDK."`, and expanded Quickstart tabs to 4 steps (`01 · Install`, `02 · A2UI`, `03 · Intelligent UI`, `04 · MCP Apps`).
- [x] **Fix package filter chips, odd-card pairing, live count, and protocol grouping (`F11`, `F24`):**
  - `site/src/pages/index.astro` & `site/src/styles/landing.css`: Consolidated filter chips into one unwrapped row (`All (12)`, `A2UI (5)`, `IUI & MCP (4)`, `Shared & Agents (3)`), replaced brittle `:nth-child(odd)` CSS with a JS-toggled `.is-solo-last` class when visible card count is odd, added a polite `aria-live` status count (`"Showing N of 12 packages"`), and added color-coded protocol tags on every card (`A2UI`, `INTELLIGENT UI`, `MCP APPS`, `SHARED`, `AGENTS`).
- [x] **Fix copy buttons, `Retry` tab contradiction, `Approve rollout`, and `Replay` reduced motion (`F4`, `F13`, `F14`):**
  - `site/src/pages/index.astro`: Gated `COPIED` strictly inside `navigator.clipboard.writeText(...).then(...)`; shows `FAILED` on rejection or unavailable API and announces outcomes via `#sw-live-announcer`.
  - Tied the `Retry` tab badge tone and label to the active stage (`01` → amber `SCHEMA ERROR`, `02` → cyan `RETRYING`, `03` → emerald `RETRY · RECOVERED`), resets `Retry` → `Express` on skin switch, and confirms `Approve rollout` with `Action sent ✓` + announcer output.
  - Guarded `Replay` auto-advance behind `prefers-reduced-motion: reduce` (steps straight to final stage with status text) and announces start/stop/complete via live region.

---

## Phase 4 — Editorial Polish & Verification

- [x] **Trim em-dash density & flatten preview-card nesting (`F26`):**
  - Trimmed prose em dashes across `docs/README.md` and `site/src/pages/index.astro` (only 3 actual `—` characters remain in `site/dist/index.html`; the detector's `17` count includes `--prerelease` CLI flags).
  - Softened `.sw-skin-bar` framing inside `.sw-preview-col` (removed redundant outer border) and muted it when viewing non-A2UI rails.
- [x] **Run full build, link check, detector, and visual re-verification:**
  - `pnpm --dir site build && pnpm --dir site check:links` — 15 HTML pages, 3,464 words indexed, 0 broken internal links or anchors.
  - `impeccable detect --viewport 1440x900` on `/`: down from 30 findings (27 warnings) to 3 (2 advisories + `nested-cards` warning); `/` at `390×844` down from 33 findings (incl. 2 overflow hits) to 10 (only `nested-cards` warning).
  - Verified all interactive flows via headless CDP (`verify-interactions.mjs`): Retry badge states, skin switch reset, Approve rollout confirmation, Intelligent UI & MCP Apps rails, `A2UI (5)` odd-card span + count, clipboard failure `FAILED` state, Quickstart `04 · MCP Apps`, Replay reduced-motion behavior, `/docs/` dark default, and Mermaid light-mode re-render with 0 console/page errors.
  - Visually inspected `1440×900` (A2UI, Intelligent UI, MCP Apps rails + full page) and `390×844` screenshots. *(Optional next step: run `/impeccable critique` again to record the updated score in `.impeccable/critique/`.)*

---

## Open Decisions to Confirm Before Phase 2/3 Execution

1. **Theme default (`F16`):** Default `/docs/` to `dark` to match `/` (keeping light mode selectable via `ThemeSelect`), or build a full light-mode Alabaster theme + toggle on `/`?
2. **Hero workbench depth (`F1`):** Implement full interactive 3-rail switching (`A2UI Express` | `Intelligent UI` | `MCP Apps`) directly in the workbench, or keep A2UI Express interactive and add compact preview tabs for the other two rails?
3. **Commit boundary:** Land Phase 1–2 as a first PR/commit (facts, nav, mobile overflow, tables, Mermaid) before Phase 3 (workbench expansion), or ship all phases together?
