# Surfacekraft Documentation

**Surfacekraft** is the modular .NET 10 SDK, `Microsoft.Extensions.AI` middleware, ASP.NET Core hosting suite, and Roslyn source generator for [**A2UI** (Agent-to-User Interface)](https://a2ui.org/) (`v0.8`–`v1.0`), **Open Intelligent UI**, and **MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`)**.

With Surfacekraft, your .NET agents and applications can compose declarative catalog-bound UI (A2UI), streamed sandboxed HTML/CSS/SVG/JS widgets (Open Intelligent UI), and server-authored `ui://` mini-apps (MCP Apps) without coupling your backend to a specific frontend framework or model provider.

---

## What Can You Build with Surfacekraft?

- **Generative UI Chat & Agent Apps:** Wrap any `Microsoft.Extensions.AI` `IChatClient` with `.UseA2ui(...)`, `.UseIntelligentUi(...)`, or `.UseMcpApps(...)` for streaming compilation, AOT-safe tool-call delta extraction (`Surfacekraft.Abstractions`), validation retries, and Express → DirectJson fallback—with zero ASP.NET Core dependency.
- **4-Rail Real-Time Web Hosts:** Host agents in ASP.NET Core with **AG-UI** (`Surfacekraft.A2ui.Hosting.AgUi`, `Surfacekraft.IntelligentUi.Hosting.AgUi`, `Surfacekraft.McpApps.Hosting.AgUi`) or **CopilotKit Runtime v2** (`Surfacekraft.A2ui.Hosting.CopilotKit`) to route turns across **Text**, **A2UI**, **Open Intelligent UI**, and **MCP Apps** behind a single endpoint with shared model context, collision policies, and OpenTelemetry diagnostics.
- **Strongly-Typed C# UI Surfaces:** Construct A2UI `v0.9` and `v1.0` interfaces directly in C# using built-in fluent builders—or compile your own custom catalog JSON schemas into zero-reflection, Native AOT-compatible C# builders at build time with `Surfacekraft.A2ui.SourceGenerator`.
- **Multi-Agent & A2A Systems:** Negotiate A2UI capabilities over Agent-to-Agent (**A2A**) transports (`Surfacekraft.A2ui.AgentSdk.A2a`), isolate surface ownership across sub-agents (`A2uiSubagentMap`), export portable `SKILL.md` bundles (`SkillGenerator`), and handle bidirectional v1.0 RPC function calls between the renderer and your .NET backend.

---

## Package Architecture

All runtime libraries target `net10.0` with trimming and Native AOT compatibility annotations (`IsTrimmable` / `IsAotCompatible`), XML documentation, deterministic builds, and SourceLink symbols. `Surfacekraft.A2ui.SourceGenerator` targets `netstandard2.0` as an incremental Roslyn analyzer.

```mermaid
flowchart TD
    ABS["Surfacekraft.Abstractions (ToolArgsDelta plugins, CollisionPolicy, Diagnostics)"]
    SG["Surfacekraft.A2ui.SourceGenerator (Compile-time C# catalog codegen)"] -.->|Generates builders targeting| SDK["Surfacekraft.A2ui.AgentSdk (Catalogs, Express & DirectJson, Streaming, Builders, Macros, RPC)"]
    SDK --> A2A["Surfacekraft.A2ui.AgentSdk.A2a (A2A negotiation & A2ui / IUI / MCP DataParts)"]
    A2A --> AF["Surfacekraft.A2ui.AgentSdk.AgentFramework (A2uiAgentBuilder, SurfacekraftAgentBuilder, SubagentMaps)"]
    SDK --> MEAI["Surfacekraft.A2ui.Extensions.AI (IChatClient UseA2ui middleware & retries)"]
    MEAI --> AGUI["Surfacekraft.A2ui.Hosting.AgUi (ASP.NET Core AG-UI A2UI host)"]
    AGUI --> CK["Surfacekraft.A2ui.Hosting.CopilotKit (CopilotKit Runtime v2 endpoints & envelope)"]
    ABS --> IUI["Surfacekraft.IntelligentUi (UseIntelligentUi, validator IUI001-007, host functions, routers)"]
    IUI --> AF
    IUI --> IUI_H["Surfacekraft.IntelligentUi.Hosting.AgUi (Widget agent, 4-rail router, sandbox endpoints)"]
    AGUI --> IUI_H
    ABS --> MCP["Surfacekraft.McpApps (UseMcpApps, McpClientAppHostBackend, cache, policy & tokens)"]
    MCP --> MCP_H["Surfacekraft.McpApps.Hosting.AgUi (McpAppAguiBridgeAgent & host bridge endpoints)"]
    AGUI --> MCP_H
```

### Choose the Right Packages for Your Scenario

| If you want to... | Install | Guide |
|---|---|---|
| Share custom streaming tool-arg delta plugins across OpenAI, Anthropic, Gemini, or Bedrock (zero vendor packages) | `Surfacekraft.Abstractions` | [Open Intelligent UI](./intelligent-ui.md#multi-provider-streaming-via-itoolargsdeltaextractor-plugins-zero-extra-packages), [MCP Apps](./mcp-apps.md) |
| Parse/stream A2UI responses, validate payloads, expand macros, or build UI trees with minimal dependencies | `Surfacekraft.A2ui.AgentSdk` | [Getting Started](./getting-started.md), [Catalogs, Validation & Macros](./catalogs-and-validation.md) |
| Add declarative A2UI to an existing `Microsoft.Extensions.AI` (`IChatClient`) pipeline with retries and format fallback | `Surfacekraft.A2ui.Extensions.AI` | [Microsoft.Extensions.AI Middleware](./extensions-ai.md) |
| Stream progressive A2UI surfaces from ASP.NET Core to an AG-UI web frontend | `Surfacekraft.A2ui.Hosting.AgUi` | [ASP.NET Core Hosting: AG-UI & CopilotKit](./hosting-agui-and-copilotkit.md) |
| Connect an ASP.NET Core backend to a CopilotKit v2 frontend (`<CopilotKit>`, `/info` capability flags) | `Surfacekraft.A2ui.Hosting.CopilotKit` | [ASP.NET Core Hosting: AG-UI & CopilotKit](./hosting-agui-and-copilotkit.md#copilotkit-integration-surfacekrafta2uihostingcopilotkit) |
| Stream sandboxed Intelligent UI widgets from any `IChatClient` (`UseIntelligentUi`) with CSP/validation (`IUI001`–`IUI007`), host functions, and routers | `Surfacekraft.IntelligentUi` | [Open Intelligent UI](./intelligent-ui.md) |
| Host Intelligent UI widgets and 4-rail routing (`Text`, `A2UI`, `Intelligent UI`, `MCP Apps`) over ASP.NET Core AG-UI | `Surfacekraft.IntelligentUi.Hosting.AgUi` | [Open Intelligent UI](./intelligent-ui.md#hybrid-intelligent-ui-routing-intelligentuiaguiagent) |
| Author or consume SEP-1865 MCP Apps from any `IChatClient` (`UseMcpApps`, `McpClientAppHostBackend`, `AddMcpAppClient`, `McpAppClientSession`) | `Surfacekraft.McpApps` | [MCP Apps](./mcp-apps.md) |
| Bridge `ui://` MCP Apps into AG-UI with mediated `/resource`, `/tools/call`, `/resources/read`, and `/context` endpoints | `Surfacekraft.McpApps.Hosting.AgUi` | [MCP Apps](./mcp-apps.md#hosting--mediating-mcp-apps-over-ag-ui) |
| Generate strongly-typed C# component builders and enums from your own `catalog.json` at compile time | `Surfacekraft.A2ui.SourceGenerator` + `Surfacekraft.A2ui.AgentSdk` | [Fluent C# Builders & Source Generator](./builders-and-source-generator.md) |
| Coordinate multi-rail prompts/routers (`SurfacekraftAgentBuilder`), sub-agent IDs (`SurfacekraftSubagentMap`), or A2A negotiation | `Surfacekraft.A2ui.AgentSdk.AgentFramework`, `Surfacekraft.A2ui.AgentSdk.A2a` | [Agents, A2A, Skills & RPC](./agents-a2a-and-rpc.md) |

---

## Protocol Version Support

Surfacekraft supports all published A2UI protocol versions in a single unified SDK:

| Version | Enum Value | Wire Version | Key Capabilities |
|---|---|---|---|
| **v1.0** *(Recommended)* | `A2uiVersion.V10` | `"1.0"` | `createSurface`, `updateComponents`, `updateDataModel` (explicit `null` deletion), `deleteSurface`, `@`-prefixed component envelopes (`@catalogId`, `@accessibility`, `@metadata`, `@checks`), `@path` / `@call` bindings, and bidirectional RPC (`callAgentFunction` / `callRendererFunction`) |
| **v0.9.1** | `A2uiVersion.V091` | `"v0.9.1"` | `application/a2ui+json` MIME type, flat component model (`createSurface`, `updateComponents`, `updateDataModel`, `deleteSurface`) |
| **v0.9** | `A2uiVersion.V09` | `"v0.9"` | Flat component model, bundled Basic Catalog, v0.9 fluent C# builders and source generator support |
| **v0.8** | `A2uiVersion.V08` | `"v0.8"` | Legacy `beginRendering`, `surfaceUpdate`, `dataModelUpdate`, `deleteSurface` compatibility |

---

## Documentation Map

1. **[Supported Protocols](./supported-protocols.md)** — Compare **A2UI**, **Open Intelligent UI**, and **MCP Apps** side by side and see how all three compose behind one AG-UI host.
2. **[Getting Started](./getting-started.md)** — Install packages, run a 5-minute console quickstart, add `IChatClient` middleware, stream over ASP.NET Core AG-UI, and launch the interactive Playground.
3. **[Core Concepts & Inference Formats](./concepts-and-formats.md)** — Understand Surfaces, flat component graphs, reactive data bindings, actions, capability negotiation, and the **Express DSL** (`<a2ui>`) vs **DirectJson** (`<a2ui-json>`) formats.
4. **[Catalogs, Validation & Macros](./catalogs-and-validation.md)** — Load bundled or custom catalogs, prune components/functions, validate topologies and multi-turn `RendererState`, repair malformed JSON, and define server-side composite macros.
5. **[Fluent C# Builders & Source Generator](./builders-and-source-generator.md)** — Author type-safe `v0.9` / `v1.0` component trees in C# and generate custom catalog APIs at compile time with `Surfacekraft.A2ui.SourceGenerator`.
6. **[Microsoft.Extensions.AI Middleware](./extensions-ai.md)** — Configure `UseA2ui(...)`, per-request options, streaming `AIContent` events, validation retry loops, and Express-to-DirectJson fallback.
7. **[ASP.NET Core Hosting: AG-UI & CopilotKit](./hosting-agui-and-copilotkit.md)** — Stream progressive surfaces via `ACTIVITY_SNAPSHOT` / `ACTIVITY_DELTA`, configure `OperationsPropertyName`, support multi-turn surface edits, and map CopilotKit Runtime v2 endpoints.
8. **[Open Intelligent UI](./intelligent-ui.md)** — Stream sandboxed Intelligent UI widgets from `UseIntelligentUi()` or ASP.NET Core, enforce `IUI001`–`IUI007` and typed host functions, register multi-provider delta extractors, and route across Text, A2UI, Intelligent UI, and MCP Apps with `IntelligentUiAguiAgent`.
9. **[Agent Orchestration, A2A, Skills & RPC](./agents-a2a-and-rpc.md)** — Use `A2uiAgentBuilder`, multi-rail `SurfacekraftAgentBuilder` (with `WithPresentationRouter`), `SurfacekraftSubagentMap`, A2A capability negotiation, `SKILL.md` generation, and v1.0 bidirectional function calls.
10. **[Observability, Metrics & Error Handling](./observability.md)** — Subscribe to OpenTelemetry traces and metrics across A2UI, Intelligent UI, and MCP Apps, plus run/bridge observers and typed `A2uiError` exceptions.
11. **[Interactive Playground & Model Providers](./playground-and-providers.md)** — Launch the 4-rail Playground with Aspire or standalone hosting, configure `OPENAI_API_MODE` (`chat` vs stateless `responses`), seed `Providers:Profiles` in `appsettings.json`, and manage OpenAI, Azure Foundry, OpenRouter, or local providers at runtime.
12. **[MCP Apps](./mcp-apps.md)** — Author `ui://` MCP App servers, connect via `McpClientAppHostBackend` / `AddMcpAppClient` / `McpAppClientSession`, stream `tool-input-partial` via `UseMcpApps()`, bridge into AG-UI with `McpAppAguiBridgeAgent`, and enforce confirmation tokens, session binding, collision policies, and cross-rail model context.
