# A2UI.NET Playground (Frontend)

Next.js frontend for the **A2UI.NET Playground** (`samples/client/playground`), backed by the .NET backend in [`samples/agent/a2ui_playground`](../../agent/a2ui_playground). Ask the agent for any interface ("Build a live Kubernetes production incident war room dashboard...", "Create a monthly personal finance overview...") and watch it stream **A2UI 1.0** operations rendered by **CopilotKit Gen UI 2.0**, alongside live **A2UI Express** lines, inspected JSON, C# catalog codegen, and run diagnostics.

## What it shows

- **A2UI 1.0 on .NET + CopilotKit Gen UI 2.0.** Every operation is `{ "version": "1.0", ... }`, streamed from `A2uiPlayground.Sample` (`Microsoft.Agents.AI.Hosting.AGUI` + `A2UI.Hosting.AGUI` + `A2UI.Hosting.CopilotKit`) as `generative-ui-surface` activities and rendered in the browser via `@copilotkit/react-core` 1.85.
- **A2UI Express by default.** The .NET backend (`A2UI.Extensions.AI` + `A2UI.AgentSdk`) compiles Express lines incrementally as the model streams tokens, retrying and falling back to DirectJson if needed.
- **Any OpenAI-compatible model.** `/api/models` discovers the configured .NET `IChatClient` model (`OPENAI_ENDPOINT`, `OPENAI_MODEL`, `OPENAI_API_KEY`).
- **A real catalog.** 121 components (69 standard Gen UI 2.0 components + 52 custom components backed by shadcn/ui, TanStack Charts, and MapLibre) exported to `src/a2ui/export/{catalog,inference-catalog}.json`, plus macros (`FlightCard`, `ProductCard`, and `WeatherReport` for docs previews).
- **Any design system.** Switch surfaces live between `copilotkit`, `shadcn`, `material` (Material 3 Expressive), and `byoc` (Bring your own), or pass `?ds=shadcn|material|byoc` and `?theme=dark`.
- **Workbench & docs routes.**
  - `/` (and `/playground`): interactive workbench with prompt composer, live surface floor, Express/JSON/C#/Run tabs, and inline JSON editor.
  - `/components` (and `/components/macros`): interactive catalog documentation and live previews.
  - `/start`: guided integration prompt and setup snippets for `A2UI.NET`.
  - `/watch`: deterministic replay viewer (`src/data/replay*.json`).
  - `/catalog.json`: exported A2UI 1.0 catalog document.

## Run it

Requires Node 22+, pnpm 10, and the `.NET 10` backend (`samples/agent/a2ui_playground`).

```bash
pnpm install
pnpm catalog:export   # exports src/a2ui/export/{catalog,inference-catalog}.json
pnpm dev              # http://localhost:3100 (proxied by A2uiPlayground.Sample on :5100)
```

Static build (served directly by `A2uiPlayground.Sample` without Node at runtime):

```bash
pnpm build:static     # exports catalog + writes static site to out/
```

See [`samples/agent/a2ui_playground/README.md`](../../agent/a2ui_playground/README.md) for running the full stack via .NET Aspire (`samples/A2UI.AppHost`), `Start-Playground.ps1` / `Start-Playground.ps1 -Static`, or two terminals.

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
| `src/a2ui/catalog/` | Zod component definitions, React renderers, and doc samples |
| `src/a2ui/macros/` | Playground macros (`FlightCard`, `ProductCard`, `WeatherReport`) |
| `src/a2ui/export/` | Generated `catalog.json` and `inference-catalog.json` consumed by both frontend and .NET backend |
| `src/app/` | App Router pages (`/`, `/playground`, `/components`, `/start`, `/watch`, `/catalog.json`) |
| `src/components/app/` | CopilotKit Gen UI provider, AG-UI / `run-store` bridge, animations, and send helpers |
| `src/components/playground/` | Thread, composer, Express/JSON/C#/Run inspector tabs, and JSON editor |
| `src/components/docs/` | Component catalog browser, live previews, and props tables |
| `src/design-systems/` | CopilotKit, shadcn/ui, Material 3, and BYOC overrides and theme tokens |
| `src/data/` | Recorded replay streams for `/watch` |
| `src/vendor/transitions/` | Transitions.dev UI generation runtime (`LICENSE.txt`, `ui-generation.js`) |
| `scripts/` | Catalog exporter (`export-catalog.ts`) and static export runner (`build-static.mjs`) |

## Credits

Motion recipes from transitions.dev by Jakub Antalik (https://github.com/Jakubantalik/transitions.dev). Used under its license: free to use, copy and modify in commercial and personal projects; the library itself may not be redistributed as a competing product. The recipes and their notice live in `src/styles/motion.css`.
