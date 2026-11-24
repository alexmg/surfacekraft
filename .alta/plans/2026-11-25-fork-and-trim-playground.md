---
title: Fork and Trim A2UI Playground for a2ui-dotnet
status: in-progress
created: 2026-11-25
summary: Extract CopilotKit's a2ui-playground frontend into samples/client/playground, strip CopilotKit-specific experiments and hardcoded assumptions, decouple from the CopilotKit submodule, and add .NET-first A2UI showcase features.
---

# Fork and Trim A2UI Playground for `a2ui-dotnet`

## 1. Goals & Architectural Boundaries

Move ownership of the playground frontend into `samples/client/playground` (matching `samples/client/contact`, `samples/client/restaurant`, and `samples/client/travel`) so the UI directly reflects and showcases `a2ui-dotnet` instead of wrapping an upstream CopilotKit showcase.

### Key Guardrails
- **Keep `src/` libraries clean:** `A2UI.AgentSdk`, `A2UI.Extensions.AI`, `A2UI.Hosting.AGUI`, `A2UI.Hosting.CopilotKit`, and `A2UI.SourceGenerator` keep zero playground-specific hacks. All sample conventions stay in `samples/agent/a2ui_playground/`.
- **Preserve CopilotKit wire-compatibility coverage:** Keep `tests/A2UI.Hosting.CopilotKit.Tests` passing so `A2UI.Hosting.CopilotKit` remains verified against CopilotKit Runtime v2 / GenUI v2 expectations.
- **Preserve the high-value frontend assets:** Keep the A2UI 1.0 component catalog & React renderers (`src/a2ui/`), 4 design-system skins (`copilotkit`, `shadcn`, `material`, `byoc`), two-way Express line ↔ DOM node highlighting, progressive `Blueprint` streaming reveal, and the live JSON editor.

### Keep vs. Cut Inventory (from `CopilotKit/examples/showcases/a2ui-playground`)

| Area | Action | Notes |
| --- | --- | --- |
| `src/a2ui/` (catalog, definitions, renderers, map, samples, `macros/macro.ts`, `export/`) | **Keep** | Core 121-component A2UI 1.0 renderer + catalog definitions; update `macros` & `export` to align with .NET backend. |
| `src/components/playground/`, `src/components/app/`, `src/components/docs/`, `src/components/build-studio/`, `src/components/ui/`, `src/design-systems/` | **Keep & Trim** | Core workbench, Lines/JSON/Run tabs, `/components` catalog docs, `/watch` build studio, and 4 design systems. |
| `src/components/site/` (`site-header.tsx`, `brand.tsx`) | **Rebrand** | Replace "by CopilotKit" branding, iframe embed chrome, and upstream GitHub link with `A2UI.NET` branding and repo link. |
| `src/components/start/` (`/start`) | **Rewrite** | Replace JS/TS CopilotKit onboarding with `.NET` NuGet (`A2UI.AgentSdk`, `A2UI.Extensions.AI`, `A2UI.Hosting.AGUI`, `A2UI.SourceGenerator`) snippets. |
| `src/app/jev/`, `src/components/jev/`, `src/jev/` | **Delete** | Upstream Jev/Typesafe-AI experiment; unused by .NET backend. |
| `src/app/adk/`, `src/app/minimal/`, `src/app/evals/`, `src/evals/`, `src/app/skills/`, `src/app/snapshot/` | **Delete** | Upstream demos, eval runner, and screenshot utility unrelated to .NET sample. |
| `src/app/api/*`, `src/agent/`, `src/proxy.ts` | **Delete** | Node.js backend/routes; all APIs are served by `A2uiPlayground.Sample` (.NET). |
| `src/lib/model-options.ts`, `src/components/app/providers.tsx` | **Refactor** | Replace hardcoded `gemini`/`gemma`/`gpt` slots and `auto`/`fixed`/`dynamic` mode with backend-driven model/capability discovery. |

---

## 2. Implementation Plan

### Phase 1: Fork & Wire `samples/client/playground` Baseline
- [x] Copy the playground Next.js app from `CopilotKit/examples/showcases/a2ui-playground` into `samples/client/playground/` (excluding `node_modules`, `.next`, and build artifacts).
- [x] Verify standalone frontend build/dev (`pnpm install`, `pnpm typecheck`, `pnpm catalog:export`, `pnpm exec next dev --port 3100`).
- [x] Update `samples/A2UI.AppHost/Program.cs`, `samples/agent/a2ui_playground/Start-Playground.ps1`, and `samples/agent/a2ui_playground/CatalogService.cs` to resolve the frontend and `inference-catalog.json` from `samples/client/playground`.
- [x] Update `samples/agent/a2ui_playground/README.md` to reflect the new `samples/client/playground` path.

### Phase 2: Trim Upstream Baggage & Rebrand
- [ ] Remove unused routes and modules: `src/app/jev/`, `src/components/jev/`, `src/jev/`, `src/app/adk/`, `src/app/minimal/`, `src/app/evals/`, `src/evals/`, `src/app/skills/`, `src/app/snapshot/`, `src/app/api/`, `src/agent/`, `src/proxy.ts`, `src/data/evals.json`, and upstream-only scripts (`evals.ts`, `drive.mjs`, etc.).
- [ ] Prune unused npm packages from `samples/client/playground/package.json` (such as `openai`, `@typesafe-ai/sdk`, `puppeteer-core`, `@copilotkit/runtime` if not imported client-side) and regenerate `pnpm-lock.yaml`.
- [ ] Simplify `next.config.ts` (remove `copilotkit.ai` `frame-ancestors`, `/build` → `/watch` redirect if not needed or keep clean, remove `@copilotkit/runtime` from `serverExternalPackages`).
- [ ] Rebrand `src/components/site/site-header.tsx`, `src/app/layout.tsx`, and `src/app/playground/page.tsx` for **A2UI.NET Playground** (remove `?embed=1` CopilotKit-docs iframe header logic and upstream `SOURCE_URL` pointing to CopilotKit).
- [ ] Verify `pnpm typecheck` and `pnpm build` succeed cleanly after trimming.

### Phase 3: Decouple Hardcoded Models, Prompts & Onboarding
- [ ] Replace the hardcoded `gemini`/`gemma`/`gpt` options in `src/lib/model-options.ts` and `src/components/app/providers.tsx` with dynamic models returned by `GET /api/models` (id, display label, provider/endpoint note, availability, reason).
- [ ] Update `samples/agent/a2ui_playground/Program.cs` `GET /api/models` (and `PlaygroundOptions`) to emit the real configured model(s) instead of shoehorning into the `gpt` slot.
- [ ] Clean up `src/components/playground/composer.tsx`:
  - Replace hardcoded `fixed`/`dynamic`/`auto` router state with `.NET`-relevant execution controls (format: `Express` vs `DirectJson`, plus optional catalog/tool toggles).
  - Fix `STARTERS` and `SUGGESTIONS` so every prompt works out-of-the-box against the .NET backend (exercise `FlightCard` and `ProductCard` macros; remove broken `WeatherReport` / `fixed` template suggestions unless backed by a sample .NET tool).
- [ ] Rewrite `src/components/start/` (`/start`) for `.NET`:
  - Show NuGet installation (`A2UI.AgentSdk`, `A2UI.Extensions.AI`, `A2UI.Hosting.AGUI`, `A2UI.SourceGenerator`), `IChatClient` + `.UseA2ui(...)`, `A2uiAguiAgent` + `MapAGUIServer(...)`, and strongly-typed catalog generation via `A2UI.SourceGenerator`.

### Phase 4: Add `.NET`-First Showcase Features
- [ ] **Macro Expansion Inspector (`MacroExpander`):**
  - Update `PlaygroundPipelineObserver.cs` to report real expanded macro counts (replacing hardcoded `["macros"] = 0`) and emit macro expansion metadata (authored macro call vs. expanded primitive components).
  - Add an **Authored / Expanded** toggle in the frontend Lines/JSON inspector so users can see the single macro line the LLM wrote vs. the expanded A2UI 1.0 primitives sent to the browser.
- [ ] **Retry, Repair & Fallback Trace (`A2uiChatClient` + `A2uiValidator`):**
  - Emit structured attempt diagnostics in `PlaygroundPipelineObserver.cs` (`AttemptStarted`, `ValidationFailed` with exact compiler/validator errors, `FallbackToDirectJson`).
  - Surface per-attempt history in the **Run** tab so users can see Express compile failures, retry prompts, and Express → DirectJson fallback in action.
- [ ] **Catalog & Prompt Snippet Inspector (`CatalogConfig` + `PromptGenerator`):**
  - Add a backend endpoint (`GET /api/catalog`) exposing available catalogs (Full Playground v1.0, Basic Catalog v0.9/v1.0, or pruned subset) and the generated `PromptSnippet` + character/component counts.
  - Add a **Catalog / Prompt** view (or drawer) in the playground so developers can inspect what `A2uiGenerator` actually sends to the LLM.
- [ ] **Live `dataModel` & Client Action Log:**
  - Add a **Data & Actions** tab (or sub-panel) in the right pane showing the selected surface's live `dataModel` JSON and a stream of `userAction` payloads sent when interacting with buttons, sliders, and forms.
- [ ] **C# Builder / Source Generator Code Tab:**
  - Add a **C#** tab alongside **Express** and **JSON** showing equivalent `A2UI.AgentSdk.Builder` / `A2UI.SourceGenerator` fluent C# code for the selected surface (via a backend endpoint or formatter).
- [ ] *(Optional follow-on)* **Tool-Calling Mode (`SendA2uiToClientToolset`):**
  - Add a preset or toggle demonstrating `IChatClient` tool calling against local sample data (e.g., flights/products/weather mock tools) before composing A2UI.

### Phase 5: Static Hosting Option, Tests & Submodule Cleanup
- [ ] Configure `samples/client/playground` for optional static export (`next build` → served from `A2uiPlayground.Sample` in non-dev/Release mode) so users can run `dotnet run` without Node/`pnpm`, while keeping `next dev` + YARP HMR for frontend development.
- [ ] Update `tests/A2uiPlayground.Sample.Tests/AspireAppHostTests.cs` and `PlaygroundBackendTests.cs` to match `samples/client/playground` and the updated `/api/models` + macro/pipeline event payloads.
- [ ] Update `tests/A2UI.AgentSdk.Tests/CopilotKitPlaygroundCatalogTests.cs` (and `Paths.cs`) to load `inference-catalog.json` from `samples/client/playground` (or a dedicated test fixture) instead of the `CopilotKit` submodule.
- [ ] Decide whether to remove the `CopilotKit` sparse submodule entirely (`git submodule deinit CopilotKit`, remove from `.gitmodules`, remove `scripts/Update-CopilotKitSubmodule.ps1`, update root `README.md`) and verify the full `dotnet test` suite + live Aspire browser E2E pass.
