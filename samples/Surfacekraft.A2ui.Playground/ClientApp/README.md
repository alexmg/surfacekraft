# Surfacekraft Playground (Frontend)

Next.js frontend for the **Surfacekraft Playground** (`samples/Surfacekraft.A2ui.Playground/ClientApp`), backed by the .NET backend in [`samples/Surfacekraft.A2ui.Playground`](..). Ask the agent for any interface ("Build a live Kubernetes production incident war room dashboard...", "Create a monthly personal finance overview...") and watch it stream **A2UI 1.0** operations rendered by the first-party **A2UI v1.0 React engine**, alongside live **A2UI Express** lines, inspected JSON, C# catalog codegen, and run diagnostics.

## What it shows

- **A2UI 1.0 on .NET + pure AG-UI.** Every operation is `{ "version": "1.0", ... }`, streamed from `Surfacekraft.A2ui.Playground` (`Microsoft.Agents.AI.Hosting.AGUI` + `Surfacekraft.A2ui.Hosting.AgUi`) as `a2ui-surface` activities over `@ag-ui/client` and rendered in the browser by the first-party A2UI engine (`src/lib/a2ui-engine/`) and standard catalog (`src/a2ui/standard/`).
- **A2UI Express by default.** The .NET backend (`Surfacekraft.A2ui.Extensions.AI` + `Surfacekraft.A2ui.AgentSdk`) compiles Express lines incrementally as the model streams tokens, retrying and falling back to DirectJson if needed.
- **Any OpenAI-compatible model.** `/api/models` discovers the configured .NET `IChatClient` model (`OPENAI_ENDPOINT`, `OPENAI_MODEL`, `OPENAI_API_KEY`).
- **A real catalog.** 121 components (69 standard A2UI v1.0 components + 52 custom components backed by shadcn/ui, TanStack Charts, and MapLibre) exported to `src/a2ui/export/{catalog,inference-catalog}.json`, plus macros (`FlightCard`, `ProductCard`, and `WeatherReport` for docs previews).
- **Any design system.** Switch surfaces live between `a2ui`, `shadcn`, `material` (Material 3 Expressive), and `byoc` (Bring your own), or pass `?ds=shadcn|material|byoc` and `?theme=dark`.
- **Workbench & docs routes.**
  - `/` (and `/playground`): interactive workbench with prompt composer, live surface floor, Express/JSON/C#/Run tabs, and inline JSON editor.
  - `/components` (and `/components/macros`): interactive catalog documentation and live previews.
  - `/start`: guided integration prompt and setup snippets for `Surfacekraft`.
  - `/watch`: deterministic replay viewer (`src/data/replay*.json`).
  - `/catalog.json`: exported A2UI 1.0 catalog document.

## Run it

Requires Node 22+, pnpm 10, and the `.NET 10` backend (`samples/Surfacekraft.A2ui.Playground`).

```bash
pnpm install
pnpm catalog:export   # exports src/a2ui/export/{catalog,inference-catalog}.json
pnpm dev              # http://localhost:3100 (proxied by Surfacekraft.A2ui.Playground on :5100)
```

Static build (served directly by `Surfacekraft.A2ui.Playground` without Node at runtime):

```bash
pnpm build:static     # exports catalog + writes static site to out/
```

See [`samples/Surfacekraft.A2ui.Playground/README.md`](../README.md) for running the full stack via .NET Aspire (`samples/Surfacekraft.A2ui.AppHost`), `Start-Playground.ps1` / `Start-Playground.ps1 -Static`, or two terminals.

## Scripts

```bash
pnpm typecheck        # TypeScript check
pnpm catalog:export   # regenerate src/a2ui/export/{catalog,inference-catalog}.json
pnpm build:static     # build static export into out/ (pass -- --wwwroot to copy to backend wwwroot/)
pnpm build            # standard Next.js production build
```

## Layout

| Path | What it holds |
| --- | --- |
| `src/a2ui/standard/` | First-party A2UI v1.0 standard catalog renderers and schemas (69 components) |
| `src/a2ui/catalog/` | Zod component definitions, React renderers, and doc samples |
| `src/a2ui/macros/` | Playground macros (`FlightCard`, `ProductCard`, `WeatherReport`) |
| `src/a2ui/export/` | Generated `catalog.json` and `inference-catalog.json` consumed by both frontend and .NET backend |
| `src/app/` | App Router pages (`/`, `/playground`, `/components`, `/start`, `/watch`, `/catalog.json`) |
| `src/components/app/` | AG-UI provider, A2UI surface runtime & `run-store` bridge, animations, and send helpers |
| `src/components/playground/` | Thread, composer, Express/JSON/C#/Run inspector tabs, and JSON editor |
| `src/components/docs/` | Component catalog browser, live previews, and props tables |
| `src/design-systems/` | A2UI, shadcn/ui, Material 3, and BYOC overrides and theme tokens |
| `src/lib/a2ui-engine/` | First-party A2UI v1.0 catalog compiler, evaluator, and React surface renderer |
| `src/lib/agui-client/` | `@ag-ui/client` wrapper, `AguiProvider`, `useAgent`, and activity hooks |
| `src/data/` | Recorded replay streams for `/watch` |
| `src/vendor/transitions/` | Transitions.dev UI generation runtime (`LICENSE.txt`, `ui-generation.js`) |
| `scripts/` | Catalog exporter (`export-catalog.ts`) and static export runner (`build-static.mjs`) |
| `THIRD_PARTY_NOTICES.md` | Third-party licenses and upstream attribution notices (CopilotKit MIT, Transitions.dev) |

## Credits

- **CopilotKit (`a2ui-playground`):** Portions of this Playground frontend—including the workbench structure, custom catalog component definitions/renderers/samples, design-system showcase scaffolding, and `/components`, `/start`, and `/watch` flows—were originally forked from CopilotKit's [`a2ui-playground`](https://github.com/CopilotKit/CopilotKit/tree/main/examples/showcases/a2ui-playground) showcase (MIT License, `Copyright (c) Atai Barkai`) and adapted for Surfacekraft's `.NET 10` AG-UI backend, first-party A2UI `v1.0` engine, Code Analyzer (`code-analyzer/v1`), MCP/model-provider drawers, and Obsidian Signal Compiler Workbench design. See [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) for the retained MIT license notice.
- **Transitions.dev:** Motion recipes from [transitions.dev](https://github.com/Jakubantalik/transitions.dev) by Jakub Antalik. Used under its license: free to use, copy and modify in commercial and personal projects; the library itself may not be redistributed as a competing product. The recipes and their notice live in `src/styles/motion.css` and `src/vendor/transitions/LICENSE.txt`.

