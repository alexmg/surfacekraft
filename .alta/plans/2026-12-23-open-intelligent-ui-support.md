---
title: Extend Surfacekraft with Open Intelligent UI Support
status: in-progress
created: 2026-12-23
summary: Add CopilotKit-compatible Open Generative UI (open-generative-ui / generateSandboxedUi), native .NET progressive streaming, hybrid text/A2UI/OpenGenUI presentation routing, and a sandboxed Playground renderer.
---

# Extend Surfacekraft with Open Intelligent UI Support

## Goal & Architectural Positioning

Extend Surfacekraft with a companion **Open Generative UI** rail (`activityType: "open-generative-ui"`, `generateSandboxedUi` contract) and **hybrid presentation routing** (`text` / `A2UI` / `OpenGenUI`), matching the architecture of [`CopilotKit/OpenIntelligentUI`](https://github.com/CopilotKit/OpenIntelligentUI) while keeping Surfacekraft's A2UI v1.0 libraries clean, AOT-safe, and decoupled:

- **A2UI rail (existing core):** Structured, schema-validated, design-system-independent UIs with in-place multi-turn patching.
- **Open Generative UI rail (new):** Free-form sandboxed HTML/CSS/SVG/JS widgets (3D scenes, bespoke simulations, calculators, maps, custom charts) rendered as immutable per-turn snapshots inside an isolated iframe (`websandbox` + CSP + validated host bridge).
- **Hybrid Intelligent UI routing (new):** Per-turn classifier deciding between plain text, A2UI, and Open Generative UI.

### Package Strategy

| Package / Project | Responsibility | Dependencies |
| --- | --- | --- |
| `src/Surfacekraft.A2ui.Hosting.AgUi` *(extend)* | Preserve/summarize non-A2UI activities in history; expose `RunAgentInput.Context` & `Tools` inspection helpers | Existing |
| `src/Surfacekraft.A2ui.Hosting.CopilotKit` *(extend)* | Advertise `openGenerativeUIEnabled` & `a2uiEnabled`/`a2ui` on `GET /info` | Existing |
| `src/Surfacekraft.IntelligentUi` *(new, packable)* | `open-generative-ui` emitter, AOT-safe streaming JSON `ArgsParser`, OpenAI raw tool-call arg delta tap, `generateSandboxedUi` tool/skill/validator, `OpenGenUiAguiAgent`, plus Phase 3 `IPresentationRouter` & `IntelligentUiAguiAgent` | `Surfacekraft.A2ui.Hosting.AgUi`, `Microsoft.Extensions.AI`, `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore`, `OpenAI` *(for streaming tool-arg delta tap)* |
| `tests/Surfacekraft.IntelligentUi.Tests` *(new)* | Wire-protocol parity, chunk-boundary fuzzing, validation, streaming delta tap, and ASP.NET Core AG-UI SSE integration tests | `Surfacekraft.IntelligentUi`, xUnit v3, AwesomeAssertions |
| `samples/getting-started/07-OpenGenUiServer` *(Phase 3)* | Minimal ASP.NET Core Open Generative UI & hybrid Intelligent UI sample | `Surfacekraft.IntelligentUi`, `Surfacekraft.A2ui.Hosting.CopilotKit` |
| `samples/Surfacekraft.A2ui.Playground` *(Phase 4)* | Optional `Open GenUI` & `Auto` rails, theme-bridged `websandbox` + `idiomorph` renderer, inspector tab, offline replay fixture | `Surfacekraft.IntelligentUi`, `websandbox`, `idiomorph` |

### Confirmed Decisions

1. **Package & namespace:** `Surfacekraft.IntelligentUi` (aligns with branding and user expectation).
2. **Protocol alignment:** Align directly with Open Intelligent UI's `generateSandboxedUi` tool-call contract + `open-generative-ui` AG-UI events, using an AOT-safe streaming `Utf8JsonReader` `OpenGenUiArgsParser` + OpenAI raw tool-call argument delta tap for native .NET progressive streaming (with automatic buffered `FunctionCallContent` fallback for providers that don't emit arg deltas).
3. **Current execution scope:** Implement **Phases 1 and 2**, verify fully, then stop to review learnings before Phases 3–5.

---

## Phase 1 — Wire Protocol, CopilotKit `/info` Interop, & Buffered `generateSandboxedUi`

- [x] **1.1 CopilotKit `/info` capability flags (`Surfacekraft.A2ui.Hosting.CopilotKit`)**
  - Added `OpenGenerativeUIEnabled`, `A2uiEnabled`, and `A2uiAgentIds` to `CopilotKitRuntimeOptions.cs` and emitted `openGenerativeUIEnabled`, `a2uiEnabled`, and `a2ui` in `CopilotKitRuntimeEndpointExtensions.cs` (`GET {prefix}/info`).
  - Verified with `CopilotKitHostingTests`.

- [x] **1.2 AG-UI history & context helpers (`Surfacekraft.A2ui.Hosting.AgUi`)**
  - Extended `AguiConversationInspector.cs` with `OpenGenerativeUiActivityType`, `ExtractContextEntries(RunAgentInput?)`, and concise `[Rendered interactive widget]` summarization for inline and middleware-stashed `open-generative-ui` activities without polluting A2UI prior-surface lookup.
  - Verified with `A2uiHostingUnitTests`.

- [x] **1.3 Scaffold `Surfacekraft.IntelligentUi` & `Surfacekraft.IntelligentUi.Tests`**
  - Created `src/Surfacekraft.IntelligentUi/Surfacekraft.IntelligentUi.csproj` + `README.md` and `tests/Surfacekraft.IntelligentUi.Tests/Surfacekraft.IntelligentUi.Tests.csproj`, added both to `Surfacekraft.slnx`, registered consumer-flattened namespaces in `CodebaseConventionTests.cs`, updated `CodeAnalyzerPlaygroundTests.cs` (`24` -> `26`), and registered `Surfacekraft.IntelligentUi` in `scripts/Verify-NuGetPackages.ps1` (including the NuGet consumer smoke test).

- [x] **1.4 Core Open Generative UI protocol types & emitter (`Surfacekraft.IntelligentUi`)**
  - Implemented `OpenGenUiConstants`, `OpenGenUiPayload`, `OpenGenUiSurfaceEmitter`, `OpenGenUiValidationSeverity`, `OpenGenUiValidationIssue`, `OpenGenUiValidator`, `OpenGenUiPrompts`, and declaration-only `OpenGenUiToolDeclaration : AIFunctionDeclaration`.

- [x] **1.5 Buffered `OpenGenUiAguiAgent` (`Surfacekraft.IntelligentUi`)**
  - Implemented `OpenGenUiAguiAgentOptions`, `OpenGenUiAguiAgent`, and `OpenGenUiServiceCollectionExtensions.AddIntelligentUiHosting`.
  - Verified end-to-end ASP.NET Core `TestServer` SSE streams, buffered validation retry (`MaxValidationRetries`), CopilotKit context/tool forwarding, and multi-turn history summarization.

---

## Phase 2 — Native .NET Progressive Streaming

- [x] **2.1 AOT-safe streaming JSON `ArgsParser` (`OpenGenUiArgsParser.cs`)**
  - Implemented a zero-reflection, character-by-character streaming JSON parser (rather than `Utf8JsonReader`, which waits for a complete string token) so `html` chunks flush live as tokens arrive while preserving UTF-16 surrogate pairs and RFC 8259 escapes across arbitrary chunk boundaries.
  - Verified wire-protocol parity, single-character chunking, out-of-order key lazy snapshots, null-field skipping, and idempotent `Complete()`.

- [x] **2.2 Native OpenAI raw tool-call argument delta extraction (`OpenAiToolArgsDeltaExtractor.cs`)**
  - Verified against `Microsoft.Extensions.AI.OpenAI`: both `OpenAIChatClient` (Chat Completions) and `OpenAIResponsesChatClient` (Responses API) already yield intermediate `ChatResponseUpdate`s carrying `RawRepresentation` (`StreamingChatCompletionUpdate` and `StreamingResponseOutputItemAddedUpdate` / `StreamingResponseFunctionCallArgumentsDeltaUpdate` / `StreamingResponseFunctionCallArgumentsDoneUpdate`).
  - Implemented `OpenGenUiToolArgsDeltaContent`, `IOpenGenUiToolArgsDeltaExtractor`, and `OpenAiToolArgsDeltaExtractor` (zero provider-bypass required; works automatically across OpenAI, Azure OpenAI, OpenRouter, Ollama, LM Studio, and vLLM via `Microsoft.Extensions.AI.OpenAI`), wired directly into `OpenGenUiAguiAgent` with automatic buffered `FunctionCallContent` fallback for non-OpenAI providers.

> **Phase 1–2 Learnings:**
> 1. **`Microsoft.Extensions.AI.OpenAI` already streams raw tool-call deltas via `ChatResponseUpdate.RawRepresentation`:** Both Chat Completions and Responses API yield per-chunk updates before materializing `FunctionCallContent`, eliminating the need for a custom text-block protocol or SDK bypass to stay 100% aligned with Open Intelligent UI's `generateSandboxedUi` tool contract.
> 2. **Character-level streaming JSON parser vs. `Utf8JsonReader`:** `Utf8JsonReader` buffers until the closing quote of a JSON string token, which would defeat incremental `html` streaming; a dedicated ~400-line AOT-safe state machine (`OpenGenUiArgsParser`) with high-surrogate holdback solves this cleanly with zero external dependencies.
> 3. **Declaration-only `AIFunctionDeclaration` prevents `FunctionInvokingChatClient` hijacking:** Subclassing `AIFunctionDeclaration` (not `AIFunction`) lets backend data/MCP tools execute via `UseFunctionInvocation()` in the same pipeline while `generateSandboxedUi` passes cleanly through to `OpenGenUiAguiAgent`.
> 4. **Native AOT `JsonArray.Add` trap:** Calling `JsonArray.Add(string)` binds to generic `Add<T>(T)` (`IL2026`/`IL3050`); explicit `Add((JsonNode?)JsonValue.Create(value))` keeps all libraries 100% trim/AOT clean.

---

## Phase 3 — Hybrid "Open Intelligent UI" Presentation Routing

- [ ] **3.1 Presentation router abstractions & implementations (`Surfacekraft.OpenGenUi`)**
  - `PresentationMode.cs` (`Text`, `A2ui`, `OpenGenUi`).
  - `PresentationDecision.cs` (`Mode`, `VisualizationKind`, `Confidence`, `Source`, `Guidance`).
  - `PresentationRoutingContext.cs` (recent conversation turns capped at 4 messages / 6,000 chars, active A2UI catalog summary, explicit user override, prior A2UI surface hint).
  - `IPresentationRouter.cs` (`RouteAsync`).
  - `FixedPresentationRouter.cs` (deterministic rail selection).
  - `ChatClientPresentationRouter.cs` (structured JSON output classification using any fast `IChatClient`, aware of the active A2UI catalog's capabilities so structured tables/cards/forms route to A2UI and bespoke 3D/diagrams/calculators/maps route to OpenGenUI).
  - `JevPresentationRouter.cs` *(optional)*: HTTP adapter for TypeSafe's System One API (`https://api.typesafe.ai/v1/systemone`, `TYPESAFE_API_KEY`) for parity with `CopilotKit/OpenIntelligentUI`.

- [ ] **3.2 Composite `IntelligentUiAguiAgent` & DI extensions**
  - Create `IntelligentUiAguiAgentOptions.cs` and `IntelligentUiAguiAgent.cs` composing:
    1. Plain text streaming via `IChatClient`,
    2. `A2uiAguiAgent` (when routed to `A2ui`, or when an explicit/sticky prior A2UI surface edit is detected), and
    3. `OpenGenUiAguiAgent` (when routed to `OpenGenUi`).
  - Honor per-request overrides from `RunAgentInput.ForwardedProperties` (e.g. `rail: "a2ui" | "open-gen-ui" | "auto"`).
  - Emit optional `surfacekraft.routing` AG-UI `CustomEvent` with the routing decision and latency for observability/Playground telemetry.
  - Add `OpenGenUiServiceCollectionExtensions.cs` (`AddOpenGenUiHosting`, `AddIntelligentUiHosting`).
  - Create `samples/getting-started/07-OpenGenUiServer` demonstrating standalone OpenGenUI and hybrid A2UI + OpenGenUI hosting with CopilotKit `/info`.

---

## Phase 4 — Playground Workbench Integration (`samples/Surfacekraft.A2ui.Playground`)

- [ ] **4.1 Playground backend integration**
  - Wire `OpenGenUiAguiAgent` + `IntelligentUiAguiAgent` into `samples/Surfacekraft.A2ui.Playground/Program.cs` (respecting `forwardedProps.rail`: default `"a2ui"`, plus `"open-gen-ui"` and `"auto"`).
  - Use `OpenGenUiStreamingMode.TextBlocks` by default in the Playground so every configured provider (OpenAI, Azure, OpenRouter, Ollama, LM Studio, vLLM) streams live HTML/CSS/JS incrementally.
  - Update `/api/agui/info` in `Program.cs` to advertise `openGenerativeUIEnabled: true` and `a2uiEnabled: true`.
  - Add Playground backend tests in `tests/Surfacekraft.A2ui.Playground.Tests/`.

- [ ] **4.2 Sandboxed `open-generative-ui` React renderer (`ClientApp`)**
  - Add `websandbox` and `idiomorph` to `samples/Surfacekraft.A2ui.Playground/ClientApp/package.json` (confirm static-export compatibility).
  - Implement under `samples/Surfacekraft.A2ui.Playground/ClientApp/src/components/open-gen-ui/`:
    - `schema.ts`: Zod schema for `open-generative-ui` activity payloads.
    - `process-partial-html.ts`: partial-HTML cleaner stripping incomplete tags/scripts for safe preview morphing.
    - `frame-content.ts`: strict CSP `<meta>` tag (allowlisted CDNs: `esm.sh`, `cdn.jsdelivr.net`, `cdnjs.cloudflare.com`, `unpkg.com`; allowlisted map tiles/images), `<script type="importmap">` (`three`, `gsap`, `d3`, `chart.js/auto`), `ResizeObserver` autosize script, and **dynamic CSS variable injection** derived from Surfacekraft's active design system (`a2ui`, `shadcn`, `material`, `byoc`) + light/dark mode.
    - `sandbox-bridge.ts`: Zod-validated host callbacks (`sendPrompt({ text })` wired to `AguiClient.runAgent`, `openLink({ url })` enforcing HTTPS + safe `noopener,noreferrer`).
    - `open-gen-ui-renderer.tsx`: throttled `ActivityMessageRenderer` with CSS-first gating, Idiomorph preview iframe, final `websandbox` iframe (`sandbox="allow-scripts"`, no `allow-same-origin`), height clamping (`50..4000px`), sequential `jsFunctions` → `jsExpressions` execution, `placeholderMessages` loading UI, `prefers-reduced-motion` support, and standalone HTML export.
  - Register `openGenUiRenderer` alongside `surfaceRenderer` in `samples/Surfacekraft.A2ui.Playground/ClientApp/src/components/app/providers.tsx`.

- [ ] **4.3 Workbench rail switcher, inspector & offline replay**
  - Add a rail toggle (`A2UI` | `Open GenUI` | `Auto`) to the Playground composer/header and forward `rail` in `Providers` `properties`.
  - Mirror `open-generative-ui` activity state into `runStore` so `WritesPane` displays live streamed CSS, HTML, JS, routing decision, and sandbox bridge calls (plus standalone HTML export).
  - Add an offline recorded streaming replay (`ClientApp/src/data/replay-opengenui.json`) so users can explore streaming Open Generative UI without provider keys.

---

## Phase 5 — Documentation, Packaging & Verification

- [ ] **5.1 Documentation**
  - Add `docs/open-generative-ui.md` covering wire protocol, security/CSP model, streaming modes (`TextBlocks` vs `ToolCall`), CopilotKit v2 direct interop, and hybrid `IntelligentUiAguiAgent` routing.
  - Update `docs/hosting-agui-and-copilotkit.md`, `docs/README.md`, `README.md`, and `PRODUCT.md`.

- [ ] **5.2 Full build, test, package & static-export verification**
  - Run `dotnet restore Surfacekraft.slnx && dotnet build Surfacekraft.slnx -c Release --no-restore`.
  - Run `dotnet test Surfacekraft.slnx -c Release --no-build` (confirming `CodebaseConventionTests`, `Surfacekraft.OpenGenUi.Tests`, `Hosting.AgUi.Tests`, `Hosting.CopilotKit.Tests`, and `Playground.Tests` all pass).
  - Run `dotnet pack Surfacekraft.slnx -c Release --no-build -o ./artifacts/packages && ./scripts/Verify-NuGetPackages.ps1 -PackagesDirectory ./artifacts/packages`.
  - Run `pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp typecheck && pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp build:static`.
  - Verify live browser behavior in the Playground (CSP enforcement, no same-origin leak, progressive preview morphing, `sendPrompt` round-trip, design-system theme sync, and hybrid routing).
