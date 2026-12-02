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
- **Primary Action:** **Get started** (`/docs/getting-started/`), supported by direct jumps to `/docs/` overview and GitHub.
- **Proof & Content:** Interactive 4-stage amber development sequence (`01 Expose · C# Agent` → `02 Bath 1 · Data Model` → `03 Bath 2 · Components` → `04 Fixed · Rendered UI`) inside a darkroom developing tray where operations visibly resolve into a rendered interface with live design-system switching (`A2UI`, `shadcn/ui`, `Material 3`, `BYOC`), plus the 7-package list, version matrix, 5-minute C# quickstart, and the 9 guides ingested from `docs/*.md` (Mermaid diagrams + Pagefind search).
- **Boundaries & Open Decisions:** Leave `samples/A2UI.Playground`, `src/`, `tests/`, `A2ui.slnx`, and `docs/archify/` untouched; no generated API reference or roadmap in v1; no fabricated logos, testimonials, pricing, or benchmarks. Base URL stays configurable; install copy positions for public NuGet.org / OSS adoption while accurately noting the staging feed until cutover.

## Direction contract

THESIS: Dramatize A2UI streaming as an amber darkroom development sequence where C# agent output and v1.0 wire operations visibly resolve onto a paper interface inside a developing tray, replacing abstract telemetry jargon with clear, physical cause-and-effect.

OWN-WORLD: Deep room brown (`#1b1209`, `#25180d`) and dense black timer housing (`#0e0e0e`) lit by warm safelight amber (`#ffb000`, `#d68925`, `#e2a352`), paired with warm enamel fiber paper (`#f6f1e6`, `#efe7d4`) and silver-gray test strips (`#8c8c8c`); Permanent Marker grease-pencil hero display, Oswald condensed structural headers, Chakra Petch digital sequence timer, Source Sans 3 reading prose, and Chivo Mono code/commands.

STORY: Visitors watch one C# `UseA2ui` stream develop through `createSurface`, `updateDataModel`, and `updateComponents` into a live UI card, switch the fixed print across four design systems without altering a byte of backend code, and click **Get started** to wire their first `.NET 10` surface.

FIRST VIEWPORT: Asymmetric two-column desktop bay (`42%` left pitch, `58%` right developing bay) under an amber safelight wash on `#1b1209` deep room brown; left holds the bold grease-pencil headline (`WATCH A SURFACE DEVELOP.`), plain `.NET 10` explanation, and bright `#ffb000` **Get started →** CTA; right holds the darkroom timer/exposure bar (`01 Expose` → `02 Bath 1` → `03 Bath 2` → `04 Fixed` + Replay) driving paired Express/JSON operations on the left and a ceramic enamel developing tray on the right where the UI card emerges and switches across `A2UI`, `shadcn/ui`, `Material 3`, and `BYOC`.

FORM: Printing darkroom under amber safelight (`signals-instruments-darkroom-safelight-bay`), seed: none (pinned) — "Surface in Development — an amber 'development' sequence where operations visibly resolve into a rendered interface. More distinctive, with a tighter visual metaphor."

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance
