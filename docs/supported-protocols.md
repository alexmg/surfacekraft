# Supported Protocols

Surfacekraft supports three complementary generative and agentic UI protocols—each available both as transport-neutral `Microsoft.Extensions.AI` middleware (`.UseA2ui()`, `.UseIntelligentUi()`, `.UseMcpApps()`) and as ASP.NET Core AG-UI hosting packages (`*.Hosting.AgUi`):

- **[A2UI (`Surfacekraft.A2ui.*`)](./concepts-and-formats.md)** — Model-authored, schema-validated declarative component trees (`v0.8`, `v0.9`, `v0.9.1`, `v1.0`) rendered natively in your host application's design system.
- **[Open Intelligent UI (`Surfacekraft.IntelligentUi` + `Surfacekraft.IntelligentUi.Hosting.AgUi`)](./intelligent-ui.md)** — Model-authored, bespoke HTML/CSS/SVG/JS widgets (`generateSandboxedUi` / `open-generative-ui`) streamed into an isolated iframe sandbox, with server CSP/importmap policy, typed host functions, streaming-safe validation retries, and 4-rail presentation routing across Text, A2UI, Intelligent UI, and MCP Apps.
- **[MCP Apps (`Surfacekraft.McpApps` + `Surfacekraft.McpApps.Hosting.AgUi`)](./mcp-apps.md)** — Developer-authored, versioned HTML mini-apps (SEP-1865 / `io.modelcontextprotocol/ui`, `ui://` resources with MIME `text/html;profile=mcp-app`) shipped by MCP servers and activated deterministically when a UI-linked tool is called, with `McpClientAppHostBackend`, `ui://` resource caching, single-use confirmation tokens, live `tool-input-partial`, and `ui/update-model-context` round-trips.

---

## Side-by-Side Comparison

| Dimension | A2UI (`Surfacekraft.A2ui.*`) | Intelligent UI (`Surfacekraft.IntelligentUi`) | MCP Apps (`Surfacekraft.McpApps`) |
| --- | --- | --- | --- |
| **Who authors the UI** | Model (declarative, catalog-bound Express or DirectJson) | Model (freeform HTML, CSS, SVG/Canvas, JS via `generateSandboxedUi`) | MCP server developer (pre-built, versioned `ui://` HTML bundle) |
| **How it activates** | Agent or presentation router | Agent or presentation router | Deterministic — invoked MCP tool declares `_meta.ui.resourceUri` |
| **Where it renders** | Natively in your host app's React/web/desktop component tree | Isolated `<iframe sandbox="allow-scripts">` (never `allow-same-origin`) with strict CSP | Isolated `<iframe sandbox="allow-scripts">` with declared `_meta.ui.csp` & permissions |
| **Security / trust model** | Safe by construction — model cannot execute arbitrary JS in your UI | Executes model-authored JS; relies on iframe isolation, `IntelligentUiCspOptions`, `IntelligentUiValidator` (`IUI001`–`IUI007`), and deny-by-default `IntelligentUiHostFunctionPolicy` confirmation tokens | Executes server-authored JS; relies on iframe isolation, `McpAppCspBuilder` (`MCPAPP001`–`MCPAPP005`), `McpAppToolFilter`, and deny-by-default `McpAppBridgePolicy` + single-use confirmation tokens & session binding |
| **Design-system fidelity** | Guaranteed — uses your real components, design tokens, accessibility, and interactions | Approximate — styled via injected CSS variables and design skill instructions (`theme-css.ts` syncs tokens and light/dark mode) | Approximate — host syncs CSS variables, theme, locale, display mode, and container dimensions via `ui/initialize` and `ui/notifications/host-context-changed` |
| **Cross-turn edits & state** | First-class — incremental `ACTIVITY_DELTA` surface patches, two-way bound `dataModel`, and structured `Event(...)` actions | Widget `title`/`summary`/`libraries` history summaries, opt-in `RecallPriorWidgetSourceOnEdit`, and structured `runtimeError` repair | Stateful inside the iframe via `tools/call` & `resources/read`, with `ui/message` and persisted `POST /context` (`ui/update-model-context`) injected into subsequent turns |
| **Host integration** | Direct — typed actions, validation rules, and client functions | Client `sendPrompt` / HTTPS `openLink` + server-mediated `IntelligentUiHostFunctionRegistry` (`POST /api/intelligent-ui/invoke`) | SEP-1865 JSON-RPC over `postMessage` (`ui/initialize`, `tools/call`, `resources/read`, `ui/message`, `ui/open-link`, `ui/update-model-context`, `ui/request-display-mode`, `tool-input-partial`, `tool-cancelled`, `teardown`) |
| **Validation & repair** | Strict schema validation against the active catalog + automatic repair/retry + Express→DirectJson fallback | Static guardrails (`IUI001`–`IUI007`) + buffered & streaming-safe replacement retries (`RetryOnStreamedValidationError`) + structured `runtimeError` repair | Server-side URI/HTML/CSP/permission validation (`MCPAPP001`–`MCPAPP005`) + graceful text/JSON fallback on non-UI hosts |
| **Progressive streaming** | Streams component nodes as Express/DirectJson tokens arrive | Streams ordered `generateSandboxedUi` parameters (`css` → chunked `/html/-` → `jsFunctions` → `jsExpressions`) via `IToolArgsDeltaExtractor` plugins | Pre-fetches `ui://` HTML and streams `ui/notifications/tool-input-partial` (`streaming_input`), then final `toolInput` and `toolResult` deltas |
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

1. `IntelligentUiAguiAgent` (`Surfacekraft.IntelligentUi.Hosting.AgUi`) routes each turn across **Text**, **A2UI** (`A2uiAguiAgent`), **Intelligent UI** (`IntelligentUiWidgetAguiAgent`), and **MCP Apps** (`PresentationMode.McpApp`) via an `IPresentationRouter` informed by `A2uiCatalogSummaryBuilder` and active `McpAppRoutingToolHint` descriptors (with configurable `McpAppCollisionPolicy`).
2. Wrapping that agent with `McpAppAguiBridgeAgent` (`Surfacekraft.McpApps.Hosting.AgUi`) intercepts any invoked MCP tool carrying a `ui://` resource URI, streams `tool-input-partial` → `tool-input` → `tool-result` `mcp-app` activities, and injects persisted `IMcpAppModelContextStore` state into subsequent turns.
3. For non-AG-UI hosts (console apps, desktop apps, SignalR, Blazor, gRPC), use `.UseA2ui()`, `.UseIntelligentUi()`, and `.UseMcpApps()` directly on any `IChatClient` — see [`samples/getting-started/09-MultiRailChatClient`](../samples/getting-started/09-MultiRailChatClient).

See each protocol's guide for full wiring details:

- [Core Concepts & Inference Formats (A2UI)](./concepts-and-formats.md)
- [ASP.NET Core Hosting: AG-UI & CopilotKit](./hosting-agui-and-copilotkit.md)
- [Open Intelligent UI](./intelligent-ui.md)
- [MCP Apps](./mcp-apps.md)
