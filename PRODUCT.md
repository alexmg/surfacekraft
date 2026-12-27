# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Primary users are .NET developers and AI/platform engineers evaluating the Agent-to-User Interface (A2UI) protocol and integrating agent-generated user interfaces into .NET applications built with `Microsoft.Extensions.AI`, Microsoft Agent Framework, ASP.NET Core AG-UI, or CopilotKit.

They arrive in two main situations:
- **Evaluating A2UI on .NET:** testing prompts, deterministic replays, streaming latency/retries, and live design-system switching in the browser to decide whether A2UI fits their agent architecture.
- **Implementing & referencing:** copying setup snippets or onboarding prompts, inspecting component props and JSON schemas, checking generated C# fluent builder code, or exploring live `.NET` workspace analysis via the Code Analyzer catalog.

## Product Purpose

Surfacekraft provides a complete .NET 10 implementation of the A2UI protocol (`v0.8`, `v0.9`, `v0.9.1`, and `v1.0`)—spanning core SDK primitives, `IChatClient` middleware, ASP.NET Core AG-UI and CopilotKit hosting, a compile-time Roslyn C# source generator, and an interactive web Playground.

It exists so .NET agents can stream structured, schema-validated, interactive UI surfaces instead of plain text or fragile raw HTML/JSX, while keeping the server contract decoupled from the frontend's visual component library. Success means a developer can verify live A2UI behavior in the Playground and wire strongly-typed, streaming A2UI surfaces into an open-source or production .NET app in minutes.

## Positioning

End-to-end, AOT-friendly .NET 10 support for A2UI that pairs incremental `A2UI Express` streaming compilation (with validation retries and automatic `DirectJson` fallback inside `Microsoft.Extensions.AI`) and compile-time Roslyn catalog codegen with a live web workbench where the exact same agent surface links line-by-line to its wire output and switches live between the A2UI standard catalog, `shadcn/ui`, Material 3 Expressive, or custom components (`BYOC`).

## Operating Context

- **.NET developer workflow:** `.NET 10` SDK, `Surfacekraft.slnx`, NuGet package consumption, .NET Aspire orchestration (`aspire run`) with OpenTelemetry distributed tracing and metrics, IDE/CLI workflows, and OpenAI-compatible `IChatClient` model endpoints.
- **Desktop-first workbench posture:** Primary target is a desktop browser (`≥1024px`, graceful down to `768px` tiled beside an IDE) running locally against the cloned repo (`dotnet run` / `aspire run`). Rather than optimizing workbench chrome for handheld phones, responsive preview of generated UIs (A2UI surfaces, Intelligent UI sandboxes, and MCP Apps iframes) is provided inside the desktop stage via a resizable `ViewportFrame` (`Mobile 375px` / `Tablet 768px` / `Full` + drag handle).
- **Web surfaces (`samples/Surfacekraft.A2ui.Playground/ClientApp`):**
  - `/` and `/playground` — interactive workbench pairing conversation and live rendered surfaces with bidirectional `A2UI Express`, JSON, C#, and Run telemetry tabs.
  - `/start` — guided integration flow, setup snippets, and copyable agent setup prompts per design system.
  - `/components` and `/components/macros` — interactive component and macro reference with live previews and prop schemas.
  - `/watch` — deterministic replay viewer for recorded A2UI streaming sessions.
  - `/catalog.json` — exported A2UI 1.0 schema consumed by renderers and agents.
- **Code Analyzer workflow:** Switchable `code-analyzer/v1` catalog backed by the Glider Roslyn MCP server over stdio for live `.sln`, `.slnx`, and `.csproj` static analysis inside the Playground.

## Capabilities and Constraints

- **Packable .NET Libraries (Apache-2.0):** `Surfacekraft.A2ui.AgentSdk`, `Surfacekraft.A2ui.AgentSdk.A2a`, `Surfacekraft.A2ui.AgentSdk.AgentFramework`, `Surfacekraft.A2ui.Extensions.AI`, `Surfacekraft.A2ui.Hosting.AgUi`, `Surfacekraft.A2ui.Hosting.CopilotKit`, `Surfacekraft.IntelligentUi`, `Surfacekraft.McpApps` (`net10.0`, with trimming/Native AOT compatibility, XML docs, deterministic builds, and embedded SourceLink symbols), plus `Surfacekraft.A2ui.SourceGenerator` (`netstandard2.0` incremental Roslyn generator).
- **Protocol Interoperability:** Supports A2UI `v0.8`–`v1.0`, `A2UI Express` and `DirectJson` inference formats, server-side macro expansion, Express decompilation, A2A version negotiation, configurable AG-UI envelope property names (`OperationsPropertyName`, supporting both `operations` and upstream `a2ui_operations`), CopilotKit-compatible Open Intelligent UI with hybrid Text/A2UI/Intelligent UI presentation routing, and MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`) with mediated sandboxed iframe rendering.
- **Dual Hosting Modes for Web UI:** Next.js 16 (App Router) + React 19 + Tailwind CSS 4 frontend runs either via a development-only HMR proxy (`:3100` behind the ASP.NET Core host at `:5100` or Aspire) or as a pre-built static export (`pnpm build:static`) served directly by the .NET backend with zero Node runtime dependency. Non-development environments always use the static export. Web UI changes must preserve static-export compatibility where applicable.
- **Multi-Design-System Rendering:** Surfaces render across four selectable systems—`a2ui`, `shadcn`, `material`, and `byoc`—in both light and dark themes.
- **Read-Only Code Analyzer Boundary:** Glider Roslyn MCP tools exposed to `code-analyzer/v1` are strictly read-only (`applyChanges: false` diff previews only; mutating refactorings, package writes, and workspace-mutating tools are excluded).
- **Public OSS & NuGet.org Direction:** Positioned as an Apache-2.0 open-source project for public NuGet.org adoption. Packages currently publish to a private GitHub Packages feed (`https://nuget.pkg.github.com/alexmg/index.json`) as a temporary staging setup; product copy, onboarding, and architecture should target public OSS `.NET` adoption rather than treating private-feed credentials as permanent product identity. *(Open decision: timing of cutover from the staging GitHub Packages feed to public NuGet.org.)*

## Brand Commitments

- **Naming:** **Surfacekraft** for the SDK and ecosystem; **Surfacekraft Playground** for the interactive web workbench and sample host (referencing *Microsoft Agent Framework & AG-UI* where host integration is described). Use protocol terms (`A2UI 1.0`, `A2UI Express`, `DirectJson`, `AG-UI`, `A2A`, `Surface`, `Catalog`, `Macro`) accurately.
- **Voice:** Clear, direct, mechanism-forward engineering prose—let live streams, code, schemas, and component behavior carry the proof without hype or filler.
- **Existing Assets & System:** Inline SVG brand marks for A2UI, `shadcn/ui`, and Material 3 (`samples/Surfacekraft.A2ui.Playground/ClientApp/src/components/site/brand.tsx`), package icon (`assets/icon.png`), and the Playground's incumbent visual design system in `samples/Surfacekraft.A2ui.Playground/ClientApp/DESIGN.md`.

## Evidence on Hand

- Nine library/generator projects under `src/`, test suites under `tests/`, and NuGet package verification (`scripts/Verify-NuGetPackages.ps1`).
- Runnable Playground host (`samples/Surfacekraft.A2ui.Playground`) and .NET Aspire AppHost (`samples/Surfacekraft.A2ui.AppHost`) with 122 `playground/v1` catalog components (69 standard A2UI v1.0 + 53 custom components across charts, maps, data, inputs, layout, feedback, and domain cards), 117 `code-analyzer/v1` components, 10 macros, C# codegen (`/api/csharp`), and Express decompilation (`/api/express`).
- Deterministic recorded streaming replays (`samples/Surfacekraft.A2ui.Playground/ClientApp/src/data/replay*.json`) enabling live-feeling inspection without model API keys.
- Upstream A2UI protocol submodule (`A2UI/`) and user-facing documentation guides (`docs/`).
- **Absences not to fabricate:** No external customer logos, user testimonials, case studies, commercial pricing tiers, SLAs, or published comparative benchmark claims exist; never invent social proof or unmeasured performance numbers.

## Product Principles

1. **Keep the mechanism visible:** Connect rendered UI directly to the `A2UI Express` lines, JSON operations, C# catalog builders, and telemetry spans that produced it.
2. **Prove renderer independence:** Treat multi-design-system switching (`a2ui`, `shadcn`, `material`, `byoc`) as first-class proof that A2UI decouples agent output from frontend styling.
3. **Frictionless evaluation to public OSS adoption:** Make browser exploration work immediately (including keyless replays and static hosting) and guide developers cleanly toward idiomatic, public-NuGet-ready .NET integration.
4. **Non-destructive live inspection:** Ensure interactive playgrounds, JSON/Express editing, and Roslyn MCP workspace analysis remain safe, truthful, and read-only on user codebases.

## Accessibility & Inclusion

- Keyboard-complete navigation with visible focus rings, skip-to-content link (`SkipLink`), accessible dialog/sheet primitives, `prefers-reduced-motion` (`motion-reduce`) support across streaming and generation animations, and full light/dark theme parity across chrome and catalog surfaces.
