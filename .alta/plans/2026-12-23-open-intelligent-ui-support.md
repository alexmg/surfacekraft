---
title: Extend Surfacekraft with Open Intelligent UI Support
status: done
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
| `samples/getting-started/07-IntelligentUiServer` *(Phase 3)* | Minimal ASP.NET Core Open Generative UI & hybrid Intelligent UI sample | `Surfacekraft.IntelligentUi`, `Surfacekraft.A2ui.Hosting.CopilotKit` |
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

- [x] **3.1 Presentation router abstractions & implementations (`Surfacekraft.IntelligentUi`)**
  - Added `PresentationMode`, `PresentationRoutingMessage`, `PresentationRoutingContext`, `PresentationDecision`, `IPresentationRouter`, `FixedPresentationRouter`, `ChatClientPresentationRouter` (provider-agnostic JSON classifier with safe fallback), `JevPresentationRouterOptions`, and `JevPresentationRouter` (AOT-safe TypeSafe System One API adapter).
  - Registered `src/Surfacekraft.IntelligentUi/Routing` in `CodebaseConventionTests.cs`.

- [x] **3.2 Composite `IntelligentUiAguiAgent` & getting-started sample**
  - Implemented `IntelligentUiAguiAgentOptions` and `IntelligentUiAguiAgent` composing plain text (`IChatClient`), `A2uiAguiAgent` (with sticky prior A2UI surface edit preservation), and `OpenGenUiAguiAgent`, honoring `forwardedProps.rail` overrides and emitting `surfacekraft.routing` `CustomEvent`s.
  - Added `PresentationRouterTests` and `IntelligentUiAguiAgentTests` (15/15 passing in `Surfacekraft.IntelligentUi.Tests`).
  - Created `samples/getting-started/07-IntelligentUiServer` demonstrating hybrid Text + A2UI + OpenGenUI hosting with CopilotKit `/info` (`a2uiEnabled: true`, `openGenerativeUIEnabled: true`).

---

## Phase 4 — Playground Workbench Integration (`samples/Surfacekraft.A2ui.Playground`)

- [x] **4.1 Playground backend integration**
  - Added `PlaygroundIntelligentUiAgent` wiring `A2uiPlaygroundAgent`, `OpenGenUiAguiAgent`, plain-text `IChatClient`, and `ChatClientPresentationRouter` into `samples/Surfacekraft.A2ui.Playground/Program.cs` (defaulting to A2UI when `forwardedProps.rail` is omitted for full backwards compatibility, switching on `rail="open-gen-ui"` or `rail="auto"`).
  - Updated `/api/agui/info` to advertise `a2uiEnabled: true` and `openGenerativeUIEnabled: true`.
  - Added `IntelligentUiPlaygroundTests` verifying `/api/agui/info`, default A2UI, forced `open-gen-ui`, and `auto` classifier routing.

- [x] **4.2 Sandboxed `open-generative-ui` React renderer (`ClientApp`)**
  - Implemented a zero-dependency, audited `<iframe sandbox="allow-scripts">` controller (`sandbox-frame.ts`, `frame-content.ts`, `process-partial-html.ts`, `theme-css.ts`, `schema.ts`, `open-gen-ui-renderer.tsx`) avoiding `@jetbrains/websandbox` UMD bundling issues while preserving full `Websandbox.connection.remote.sendPrompt` / `openLink` compatibility, strict CSP, CDN importmap (`three`, `gsap`, `d3`, `chart.js/auto`), height clamping (`50..4000px`), live design-system (`surfacekraft`, `shadcn`, `material`, `byoc`) + light/dark CSS token syncing without destroying iframe state, and standalone `.html` download.
  - Registered `openGenUiRenderer` alongside `surfaceRenderer` in `providers.tsx`.

- [x] **4.3 Workbench rail switcher & inspector**
  - Added a persisted `UI Rail` selector (`A2UI` | `Open GenUI` | `Auto`) to `Providers`, `useSend`, and `Composer` (both toolbar trigger and Design menu).
  - Updated `turns.ts`, `thread.tsx`, `agent-tap.tsx`, `run-store.ts`, and `writes-pane.tsx` (`OpenGenUiCodeView`) so `open-generative-ui` widgets render inline, record `surfacekraft.routing` timeline events, and expose live streamed HTML/CSS/JS in the side inspector.
  - Verified `pnpm typecheck` and `pnpm build:static` (137/137 static pages built cleanly).

---

## Phase 5 — Documentation, Packaging & Verification

- [x] **5.1 Documentation**
  - Added `docs/intelligent-ui.md` covering wire protocol, native .NET streaming (`IntelligentUiArgsParser` + `OpenAiToolArgsDeltaExtractor`), static guardrails, CopilotKit v2 `/info` interop, hybrid `IntelligentUiAguiAgent` routing, and sandbox security.
  - Updated `docs/README.md`, `docs/hosting-agui-and-copilotkit.md`, `README.md`, `samples/getting-started/README.md`, `PRODUCT.md`, and `Surfacekraft.slnx`.

- [x] **5.2 Full build, test, package, static-export & live browser verification**
  - `dotnet restore Surfacekraft.slnx && dotnet build Surfacekraft.slnx -c Release --no-restore -p:VerifyGliderTool=false` (`0` warnings, `0` errors).
  - `dotnet test --solution Surfacekraft.slnx -c Release --no-build` (`Passed: 1974, Failed: 0, Skipped: 0`).
  - `dotnet pack` + `./scripts/Verify-NuGetPackages.ps1` (all 8 NuGet packages + `net10.0` consumer smoke test passed).
  - `pnpm typecheck` and `pnpm build:static` (`137/137` static pages generated cleanly).
  - Live headless Edge CDP verification against static Playground on `http://127.0.0.1:5199/playground`: verified `/api/agui/info` capability flags, `UI Rail` picker (`a2ui` / `open-gen-ui`), `<iframe sandbox="allow-scripts">` isolation, strict CSP + importmap + `Websandbox` bridge + `__sk-theme` CSS variables, ResizeObserver autosizing (`160px` → `260px`), `OpenGenUiCodeView` inspector (`HTML`/`CSS`/`JS` tabs), standalone HTML download button, and zero runtime errors.
