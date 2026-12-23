# Supported Protocols

Surfacekraft supports three complementary generative and agentic UI protocols behind a single ASP.NET Core AG-UI host:

- **[A2UI (`Surfacekraft.A2ui.*`)](./concepts-and-formats.md)** — Model-authored, schema-validated declarative component trees (`v0.8`, `v0.9`, `v0.9.1`, `v1.0`) rendered natively in your host application's design system.
- **[Open Intelligent UI (`Surfacekraft.IntelligentUi`)](./intelligent-ui.md)** — Model-authored, bespoke HTML/CSS/SVG/JS widgets (`generateSandboxedUi` / `open-generative-ui`) streamed into an isolated iframe sandbox, plus hybrid per-turn presentation routing across Text, A2UI, and Intelligent UI.
- **[MCP Apps (`Surfacekraft.McpApps`)](./mcp-apps.md)** — Developer-authored, versioned HTML mini-apps (SEP-1865 / `io.modelcontextprotocol/ui`, `ui://` resources with MIME `text/html;profile=mcp-app`) shipped by MCP servers and activated deterministically when a UI-linked tool is called.

---

## Side-by-Side Comparison

| Dimension | A2UI (`Surfacekraft.A2ui.*`) | Intelligent UI (`Surfacekraft.IntelligentUi`) | MCP Apps (`Surfacekraft.McpApps`) |
| --- | --- | --- | --- |
| **Who authors the UI** | Model (declarative, catalog-bound Express or DirectJson) | Model (freeform HTML, CSS, SVG/Canvas, JS via `generateSandboxedUi`) | MCP server developer (pre-built, versioned `ui://` HTML bundle) |
| **How it activates** | Agent or presentation router | Agent or presentation router | Deterministic — invoked MCP tool declares `_meta.ui.resourceUri` |
| **Where it renders** | Natively in your host app's React/web/desktop component tree | Isolated `<iframe sandbox="allow-scripts">` (never `allow-same-origin`) with strict CSP | Isolated `<iframe sandbox="allow-scripts">` with declared `_meta.ui.csp` & permissions |
| **Security / trust model** | Safe by construction — model cannot execute arbitrary JS in your UI | Executes model-authored JS; relies on iframe isolation, CSP, `IntelligentUiValidator` (`IUI001`–`IUI006`), and a validated `postMessage` bridge (`sendPrompt`, HTTPS-only `openLink`) | Executes server-authored JS; relies on iframe isolation, `McpAppCspBuilder` (`MCPAPP001`–`MCPAPP005`), and deny-by-default `McpAppBridgePolicy` mediation |
| **Design-system fidelity** | Guaranteed — uses your real components, design tokens, accessibility, and interactions | Approximate — styled via injected CSS variables and design skill instructions (`theme-css.ts` syncs tokens and light/dark mode) | Approximate — host syncs CSS variables and theme via `ui/initialize` and live style injection |
| **Cross-turn edits & state** | First-class — incremental `ACTIVITY_DELTA` surface patches, two-way bound `dataModel`, and structured `Event(...)` actions | Self-contained widget per turn; follow-up changes typically regenerate the widget, and callbacks go back through `sendPrompt` | Stateful inside the iframe via `tools/call` & `resources/read`, with optional `ui/message` and `ui/update-model-context` |
| **Host integration** | Direct — typed actions, validation rules, and client functions | Narrow bridge — `sendPrompt` and HTTPS-only `openLink` | SEP-1865 JSON-RPC over `postMessage` (`ui/initialize`, `tools/call`, `resources/read`, `ui/message`, `ui/open-link`, `ui/update-model-context`) |
| **Validation & repair** | Strict schema validation against the active catalog + automatic repair/retry + Express→DirectJson fallback | Static guardrails (`IUI001`–`IUI006`) + optional buffered retry | Server-side URI/HTML/CSP/permission validation (`MCPAPP001`–`MCPAPP005`) + graceful text/JSON fallback on non-UI hosts |
| **Progressive streaming** | Streams component nodes as Express/DirectJson tokens arrive | Streams ordered `generateSandboxedUi` parameters (`css` → chunked `/html/-` → `jsFunctions` → `jsExpressions`) | Emits `ACTIVITY_SNAPSHOT` with `toolInput` + HTML (or lazy resource URL), then `ACTIVITY_DELTA` with `toolResult` |
| **Expressiveness ceiling** | Limited to what is in your catalog | Anything a browser can run (3D models, physics/algorithm sims, calculators, custom charts, maps) | Full web mini-apps authored, reviewed, and versioned by MCP server owners with zero UI token cost |

---

## Choosing the Right Protocol

- **Choose A2UI** when the UI belongs inside your product's component library or needs structured two-way state, tight host integration, or in-place edits across turns (`StickyA2uiSurfaceUpdates = true` keeps explicit A2UI updates on A2UI).
- **Choose Intelligent UI** for bespoke visualizations or one-off micro-tools that would never justify adding a permanent catalog component.
- **Choose MCP Apps** when an MCP server owns a deterministic, reusable mini-app that needs direct `tools/call` / `resources/read` interaction with that server.
- **Choose plain Text** for direct facts, prose, code snippets, or clarifying questions.

---

## Composing All Three in One Host

All three rails run cleanly behind a single ASP.NET Core AG-UI endpoint:

1. `IntelligentUiAguiAgent` routes each turn across **Text**, **A2UI** (`A2uiAguiAgent`), and **Intelligent UI** (`IntelligentUiWidgetAguiAgent`) via an `IPresentationRouter`.
2. Wrapping that agent with `McpAppAguiBridgeAgent` automatically intercepts any invoked MCP tool carrying a `ui://` resource URI and streams `mcp-app` activities alongside the normal tool result.
3. On the client, `AguiProvider` registers all three activity renderers (`a2ui-surface`, `open-generative-ui`, and `mcp-app`) in one conversation timeline.

See each protocol's guide for full wiring details:

- [Core Concepts & Inference Formats (A2UI)](./concepts-and-formats.md)
- [ASP.NET Core Hosting: AG-UI & CopilotKit](./hosting-agui-and-copilotkit.md)
- [Open Intelligent UI](./intelligent-ui.md)
- [MCP Apps](./mcp-apps.md)
