---
version: 1
slug: "site"
primary_target: "site"
related_targets: ["docs"]
---

# Surface Brief: Public Landing & Documentation Site (`site/`)

## Scope & Visitor Mode
- **Surface:** Single Astro + Starlight static site at `site/` serving the marketing landing page (`/`, **Persuade**) and documentation guides (`/docs/*`, **Read**).
- **Audience & Job:** .NET 10 and AI/platform engineers evaluating A2UI and wiring streaming, schema-validated agent UI into `Microsoft.Extensions.AI`, Microsoft Agent Framework, ASP.NET Core AG-UI, CopilotKit, or A2A apps.
- **Primary Action:** **Get started** (`/docs/getting-started/`), supported by **Open Playground** (`/docs/getting-started/#try-the-interactive-playground`), `/docs/` overview, and GitHub.
- **Proof & Content:** Full-width 3-stage interactive compilation workbench (`01 Expose · createSurface` -> `02 Bind · updateDataModel` -> `03 Hydrate · updateComponents` + `Replay`) paired with switchable code panes (`Express`, `v1.0 JSON`, `C# Agent`, `Retry`) and an elevated architectural-grid preview stage switching live across `A2UI`, `shadcn/ui`, `Material 3`, and `BYOC` with `0 BYTES CHANGED`, followed by the 7-package modular grid with branch filters & copy commands, version matrix (`v1.0`–`v0.8`), 5-minute quickstart tabs, and the 9 guides ingested from `docs/*.md` (Mermaid diagrams + Pagefind search).
- **Boundaries & Open Decisions:** Leave `samples/Surfacekraft.A2ui.Playground`, `src/`, `tests/`, `Surfacekraft.slnx`, and `docs/archify/` untouched (`Surfacekraft.A2ui.Playground` will be updated in a separate commit); no generated API reference or roadmap in v1; no fabricated logos, testimonials, pricing, or benchmarks. Base URL stays configurable via `PUBLIC_BASE_PATH` / `PUBLIC_SITE_URL`.

## Direction contract

THESIS: Dramatize A2UI Express compilation as a three-column dark signal workbench where typed C# and Express operations visibly compile through `createSurface`, `updateDataModel`, and `updateComponents` onto a neutral architectural-grid preview canvas, proving multi-renderer portability at a glance.

OWN-WORLD: Deep obsidian-slate ground (`#0b0e14`), machined carbon panels (`#121722`), recessed code well (`#080b10`), steel hairlines (`#242d3f`), and neutral matte-graphite architectural grid stage (`#141923` with `#1f2636` grid lines); stark pure-white primary CTAs (`#ffffff`) and slate-silver reading ink (`#e2e8f0` / `#94a3b8`); semantic IDE telemetry accents strictly reserved for signal meaning: emerald (`#10b981`) validation pills, sky cyan (`#38bdf8`) data pointers, and indigo (`#818cf8` / `#6366f1`) component graph tokens. Self-hosted `Miranda Sans` geometric grotesk display and headings, `Source Sans 3` reading prose, and `Chivo Mono` code and tabular telemetry.

STORY: Visitors grasp the compiler pipeline immediately, step through `01 Expose`, `02 Bind`, and `03 Hydrate` (or inspect `Express`, `v1.0 JSON`, `C# Agent`, and `Retry`), switch `A2UI`, `shadcn/ui`, `Material 3`, and `BYOC` on the rendered `Surfacekraft.A2ui.Extensions.AI` card with zero backend changes (`0 BYTES CHANGED`), trigger interactive `Approve rollout` v1.0 action events, and click **Get started** or **Open Playground**.

FIRST VIEWPORT: Single-row top bar (`Surfacekraft` mark + `.NET 10 · V0.8–V1.0` badge left; `Docs`, `Packages`, `Quickstart`, `Playground`, `GitHub`, and white `Get started ->` pill right). Left-aligned hero opening above the fold (`Stream Typed UI. Render Anywhere.` in bold `Miranda Sans` ~50px, 2-line subcopy, white `Get started ->` and slate `Open Playground` buttons). Below it, full-width 3-column workbench (`0.39fr / 0.22fr / 0.39fr`): left code well (`#080b10`) with format switcher (`Express | v1.0 JSON | C# Agent | Retry`) and emerald `SCHEMA VALID` badge -> middle stacked pipeline cards (`01 Expose · createSurface`, `02 Bind · updateDataModel`, `03 Hydrate · updateComponents`) + `0 BYTES CHANGED` / `Replay` -> right architectural-grid canvas with `A2UI | shadcn/ui | Material 3 | BYOC` segmented bar and centered `Surfacekraft.A2ui.Extensions.AI` UI card (`READY` + `Approve rollout` action button). Bottom edge peeks the 2-column modular packages grid (`Surfacekraft.A2ui.AgentSdk` / `Surfacekraft.A2ui.Extensions.AI`).

FORM: Obsidian Signal Compiler Workbench (`signal-workbench`), comp: `.impeccable/mocks/comp-3-signal-workbench.jpg`, seed: none (pinned) — "Implement option 3 for the site. We will update the playground to match in a separate commit."

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance
