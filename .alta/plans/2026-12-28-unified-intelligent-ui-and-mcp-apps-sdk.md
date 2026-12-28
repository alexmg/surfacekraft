---
title: Unify Open Intelligent UI and MCP Apps Across the Surfacekraft Agent SDK
status: in-progress
created: 2026-12-28
summary: Close security and protocol gaps, align Open Intelligent UI and MCP Apps with A2UI's layered package naming (Surfacekraft.Abstractions + transport-neutral MEAI packages + *.Hosting.AgUi), add a zero-extra-package AOT-safe tool-args delta adapter/plugin architecture, unify multi-rail orchestration and MCP client plumbing, add OpenTelemetry diagnostics, and extend AgentFramework and A2A interop.
---

# Unify Open Intelligent UI and MCP Apps Across the Surfacekraft Agent SDK

## Goal & Architectural Direction

Today, A2UI is implemented as a layered .NET Agent SDK (`AgentSdk` → `Extensions.AI` → `AgentFramework` / `A2a` → `Hosting.AgUi` / `Hosting.CopilotKit`), whereas `Surfacekraft.IntelligentUi` and `Surfacekraft.McpApps` were built directly at the ASP.NET Core AG-UI hosting layer. This plan brings **Open Intelligent UI** and **MCP Apps (SEP-1865)** to full first-class parity across every SDK layer—matching A2UI's naming convention—while fixing concrete security, correctness, and composition gaps surfaced by the initial implementation and the Playground integration.

### Target Layering & Package Strategy

Because `Surfacekraft.IntelligentUi` and `Surfacekraft.McpApps` have no external consumers yet, align them directly with A2UI's clean separation between transport-neutral libraries and `*.Hosting.AgUi` packages, backed by a lean **`Surfacekraft.Abstractions`** project for Surfacekraft-specific cross-protocol contracts (keeping `Surfacekraft.McpApps` completely independent of `Surfacekraft.A2ui.*`):

| Package | Target | Responsibility | Key Dependencies |
| --- | --- | --- | --- |
| `Surfacekraft.Abstractions` *(new, packable)* | `net10.0` | Surfacekraft-specific cross-protocol abstractions: `ToolArgsDeltaContent`, `IToolArgsDeltaExtractor`, `IToolArgsDeltaExtractorFactory`, `CompositeToolArgsDeltaExtractor`, `ToolArgsDeltaExtractorBuilder`, `JsonElementToolArgsDeltaExtractor`, DI registration helpers, and shared telemetry source/meter constants | `Microsoft.Extensions.AI.Abstractions`, `Microsoft.Extensions.DependencyInjection.Abstractions` *(no A2UI, no MCP, no OpenAI, no AspNetCore)* |
| `Surfacekraft.IntelligentUi` *(refactored to transport-neutral)* | `net10.0` | Transport-neutral core + `Microsoft.Extensions.AI` middleware: `IntelligentUiArgsParser`, `IntelligentUiValidator` (`IUI001`–`IUI007`), `IntelligentUiCspOptions`, `IntelligentUiToolDeclaration`, `IntelligentUiPrompts`, `IPresentationRouter` (`ChatClient`, `Jev`, `Fixed`), `IntelligentUiChatClient` (`UseIntelligentUi()`), `IntelligentUiHostFunctionRegistry`, `IntelligentUiDiagnostics`, plus built-in `OpenAiToolArgsDeltaExtractor` | `Surfacekraft.Abstractions`, `Microsoft.Extensions.AI`, `OpenAI` *(no AspNetCore, no AG-UI)* |
| `Surfacekraft.IntelligentUi.Hosting.AgUi` *(new, packable)* | `net10.0` | ASP.NET Core AG-UI hosting: `IntelligentUiWidgetAguiAgent`, `IntelligentUiAguiAgent`, `IntelligentUiSurfaceEmitter`, `IIntelligentUiRunObserver`, `MapIntelligentUiSandboxEndpoints`, `AddIntelligentUiHosting` | `Surfacekraft.IntelligentUi`, `Surfacekraft.A2ui.Hosting.AgUi` |
| `Surfacekraft.McpApps` *(refactored to transport-neutral)* | `net10.0` | Transport-neutral core + `Microsoft.Extensions.AI` middleware: `McpAppMetadataReader`, `McpAppCspBuilder`, `McpAppResourceBuilder`, `McpAppBridgePolicy`, `McpAppConfirmationTokenStore`, `McpAppToolWrapper`, `McpAppsChatClient` (`UseMcpApps()`), `McpClientAppHostBackend`, `IMcpAppResourceCache`, `IMcpAppModelContextStore`, `McpAppDiagnostics` | `Surfacekraft.Abstractions`, `Microsoft.Extensions.AI`, `ModelContextProtocol`, `ModelContextProtocol.Extensions.Apps` *(no A2UI, no AspNetCore, no AG-UI)* |
| `Surfacekraft.McpApps.Hosting.AgUi` *(new, packable)* | `net10.0` | ASP.NET Core AG-UI bridge: `McpAppAguiBridgeAgent`, `McpAppSurfaceEmitter`, `IMcpAppBridgeObserver`, `MapMcpAppHostEndpoints` (`/resource`, `/tools/call`, `/resources/read`, `/context`), `AddMcpAppsHosting` | `Surfacekraft.McpApps`, `Surfacekraft.A2ui.Hosting.AgUi` |
| `Surfacekraft.A2ui.Hosting.AgUi` *(extend)* | `net10.0` | Fix chronological stashed-activity ordering in `AguiConversationInspector`, inject active MCP App model context, align observer patterns | Existing |
| `Surfacekraft.A2ui.Hosting.CopilotKit` *(extend)* | `net10.0` | Add `McpAppsEnabled` and `McpAppsBridgeRoutePrefix` to `CopilotKitRuntimeOptions` / `GET /info` | Existing |
| `Surfacekraft.A2ui.AgentSdk.AgentFramework` *(extend)* | `net10.0` | Multi-rail `SurfacekraftAgentBuilder` and multi-rail subagent delegation alongside `A2uiSubagentMap` | Existing |
| `Surfacekraft.A2ui.AgentSdk.A2a` *(extend)* | `net10.0` | A2A extension negotiation and typed data parts for Intelligent UI and MCP Apps alongside A2UI | Existing |

> **Repository Conventions to Preserve Across All Phases:**
> - `net10.0`, `IsTrimmable`, `IsAotCompatible` (no reflection-based JSON serialization or runtime reflection over vendor SDK types; explicit `JsonValue.Create` on `JsonArray.Add`), XML docs, deterministic builds + SourceLink.
> - One top-level C# type per file with matching filename and folder-aligned or explicitly registered consumer-flattened namespaces in `tests/Surfacekraft.A2ui.SourceGenerator.Tests/CodebaseConventionTests.cs`.
> - Update `Surfacekraft.slnx`, `scripts/Verify-NuGetPackages.ps1`, and `tests/Surfacekraft.A2ui.Playground.Tests/CodeAnalyzerPlaygroundTests.cs` (solution project count assertion) whenever projects are added.

---

## Provider Tool-Call Delta Adapter / Plugin Architecture (Zero Extra Packages)

Standard `Microsoft.Extensions.AI` (`IChatClient`) adapters buffer tool-call arguments until completion and expose provider-specific streaming frames on `ChatResponseUpdate.RawRepresentation`. Because Surfacekraft libraries are `IsTrimmable` + `IsAotCompatible` (so reflecting over unknown vendor types is off the table) and we want to avoid shipping separate NuGet packages per LLM vendor, `Surfacekraft.Abstractions` defines a **three-tier AOT-safe plugin model**:

1. **Core plugin contracts in `Surfacekraft.Abstractions`:**
   ```csharp
   /// <summary>Protocol-neutral incremental tool-call argument delta content.</summary>
   public sealed class ToolArgsDeltaContent(
       string callId,
       string? toolName,
       string? argumentsDelta,
       bool isCompleted = false) : AIContent { ... }

   /// <summary>Stateful per-stream extractor inspecting ChatResponseUpdate.RawRepresentation.</summary>
   public interface IToolArgsDeltaExtractor
   {
       bool CanExtract(ChatResponseUpdate update);
       IEnumerable<ToolArgsDeltaContent> Extract(ChatResponseUpdate update);
   }

   /// <summary>Creates an isolated per-stream extractor instance (avoids cross-request state).</summary>
   public interface IToolArgsDeltaExtractorFactory
   {
       IToolArgsDeltaExtractor Create();
   }
   ```
2. **Composable registration & zero-boilerplate builder (`ToolArgsDeltaExtractorBuilder`):**
   - `CompositeToolArgsDeltaExtractor` runs per stream, always extracts any `ToolArgsDeltaContent` already present in `update.Contents` (Tier 1: direct pass-through from any `DelegatingChatClient`), and dispatches `update.RawRepresentation` to the first registered extractor where `CanExtract(update)` returns `true`.
   - Applications that *already* reference a vendor SDK (Anthropic, Google Gemini, AWS Bedrock, custom gateways) plug in a 10–15 line strongly-typed, 100% AOT-safe adapter at DI startup—with **zero extra Surfacekraft NuGet packages**:
     ```csharp
     // Stateless single-frame adapter:
     builder.Services.AddSurfacekraftToolArgsDeltaExtractor<MyProviderDeltaUpdate>(
         raw => new ToolArgsDeltaContent(raw.CallId, raw.ToolName, raw.JsonDelta, raw.IsDone));

     // Stateful per-stream adapter (e.g., Anthropic content_block_start -> input_json_delta -> content_block_stop):
     builder.Services.AddSurfacekraftToolArgsDeltaExtractor(
         () => ToolArgsDeltaExtractorBuilder
             .CreateState<Dictionary<int, (string CallId, string Name)>>()
             .On<RawContentBlockStartEvent>((state, ev) => { ... })
             .On<RawContentBlockDeltaEvent>((state, ev) => { ... })
             .On<RawContentBlockStopEvent>((state, ev) => { ... })
             .Build());
     ```
   - `UseIntelligentUi(...)`, `UseMcpApps(...)`, `IntelligentUiWidgetAguiAgent`, and `McpAppAguiBridgeAgent` resolve `IEnumerable<IToolArgsDeltaExtractorFactory>` automatically from DI (or accept explicit factories in options).
3. **Built-in extractors with graceful fallback:**
   - **`JsonElementToolArgsDeltaExtractor`** (in `Surfacekraft.Abstractions`, zero vendor dependencies): AOT-safe extractor for custom/HTTP/proxy `IChatClient` implementations that place raw SSE `JsonElement` / `JsonNode` payloads in `RawRepresentation`, natively recognizing OpenAI Chat Completions, OpenAI Responses, Anthropic `input_json_delta`, Gemini `functionCall`, and Bedrock `contentBlockDelta` JSON shapes.
   - **`OpenAiToolArgsDeltaExtractor`** (built into `Surfacekraft.IntelligentUi`, keeping existing zero-config OpenAI/Azure/OpenRouter/Ollama/LM Studio/vLLM support without adding a separate package).
   - **Automatic buffered fallback:** Any provider without a matching extractor falls back transparently to materialized `FunctionCallContent`.

---

## Phase 1 — Security, Correctness & Interop Quick Wins (P0)

Close verified security, correctness, and wire-interop gaps before refactoring package boundaries.

- [x] **1.1 Server-issued confirmation tokens & session/TTL binding for MCP Apps (`Surfacekraft.McpApps`)**
  - Add `IMcpAppSessionAccessor` (defaulting to thread/HTTP-context scope) and sliding TTL expiry to `IMcpAppHostRegistry` / `InMemoryMcpAppHostRegistry`, replacing 12-char `appId` with full-entropy opaque IDs (`RandomNumberGenerator` 128-bit base64url).
  - Add `IMcpAppConfirmationTokenStore` (`InMemoryMcpAppConfirmationTokenStore`) issuing short-lived, single-use confirmation challenge tokens bound to `(appId, sessionKey, serverId, toolName, canonicalArgumentsHash)`.
  - Update `McpAppEndpointExtensions` (`POST {prefix}/tools/call`): return `confirmationToken` in `202 confirmation_required`, and reject `confirmed: true` unless accompanied by a valid, unconsumed `confirmationToken` matching the exact request parameters (closing the client-spoofed `confirmed: true` bypass).
  - Update Playground `ClientApp/src/components/mcp-apps/jsonrpc-bridge.ts` to forward `confirmationToken` on approval.
  - Add unit & `TestServer` tests covering spoofed `confirmed: true`, argument tampering after challenge issuance, replay of consumed tokens, expired tokens, and cross-session access denial.

- [x] **1.2 Enforce `IsVisibleToModel` for app-only MCP tools (`visibility: ["app"]`)**
  - Add an SDK helper `McpAppToolFilter.FilterModelTools(...)` that excludes tools where `uiMetadata?.IsVisibleToModel == false` from LLM tool lists while retaining them in `IMcpAppHostBackend.FindToolAsync(...)` for guest iframe invocation.
  - Wire this filter into `samples/Surfacekraft.A2ui.Playground/Mcp/McpServerRegistryService.cs` (`GetActiveToolset`) and add tests verifying `visibility: ["app"]` tools are hidden from the model but callable by the owning MCP App.

- [x] **1.3 Fix chronological ordering in `AguiConversationInspector.BuildConversationSummary` (`Surfacekraft.A2ui.Hosting.AgUi`)**
  - Re-merge stashed `activity` messages (`a2ui-surface`, `open-generative-ui`, `mcp-app`) using their recorded `MessageIndex` from `AguiActivityMessageMiddleware` instead of discarding `MessageIndex` and appending them after the latest user message.
  - Include stashed A2UI surface summaries alongside inline ones.
  - Add unit tests in `Surfacekraft.A2ui.Hosting.AgUi.Tests` verifying multi-turn chronological ordering across mixed Text, A2UI, Intelligent UI, and MCP App turns.

- [x] **1.4 Advertise MCP Apps in `Surfacekraft.A2ui.Hosting.CopilotKit`**
  - Add `McpAppsEnabled` (default `false`) and optional `McpAppsBridgeRoutePrefix` to `CopilotKitRuntimeOptions` and emit `mcpAppsEnabled` (and `mcpApps` descriptor when enabled) on `GET {prefix}/info` in `CopilotKitRuntimeEndpointExtensions`.
  - Replace the hand-rolled `/api/agui/info`, `/connect`, and `/stop` endpoints in `samples/Surfacekraft.A2ui.Playground/Program.cs` with `MapCopilotKitRuntimeEndpoints(...)`, and add tests in `Surfacekraft.A2ui.Hosting.CopilotKit.Tests`.

- [x] **1.5 Preserve rich MCP tool results, binary/non-HTML resources, and `AllowLoopbackHttpCsp`**
  - Update `McpAppToolWrapper.ConvertToolResultToJson` to preserve `ImageContentBlock` (`data`, `mimeType`), `AudioContentBlock`, and `EmbeddedResourceBlock` instead of stripping them to `{"type": ...}`.
  - Introduce `McpAppResourceReadResult` (supporting both `TextResourceContents` and base64 `BlobResourceContents` with arbitrary MIME types) for `IMcpAppHostBackend.ReadResourceAsync` / `POST {prefix}/resources/read` so MCP Apps can read JSON, CSV, and binary data resources without funneling through `McpAppResourceSnapshot.Html`.
  - Propagate `McpAppHostOptions.AllowLoopbackHttpCsp` into `McpAppCspBuilder.Build(...)` in `McpClientFactory.cs`.
  - Add tests covering image/audio/embedded tool blocks, binary `resources/read`, and loopback HTTP CSP propagation.

---

## Phase 2 — Layered Package Alignment, `Microsoft.Extensions.AI` Middleware & Shared Delta Streaming (P1)

Align Intelligent UI and MCP Apps with A2UI's package architecture and lift both to transport-neutral `IChatClient` middleware.

- [x] **2.1 Create `Surfacekraft.Abstractions` and split `*.Hosting.AgUi` packages**
  - Create `src/Surfacekraft.Abstractions` targeting `net10.0` (referencing only `Microsoft.Extensions.AI.Abstractions` and `Microsoft.Extensions.DependencyInjection.Abstractions` — zero `Surfacekraft.A2ui.*`, zero MCP, zero OpenAI, zero ASP.NET Core).
  - Refactor `src/Surfacekraft.IntelligentUi` to remove `<FrameworkReference Include="Microsoft.AspNetCore.App" />` and `Surfacekraft.A2ui.Hosting.AgUi`, leaving transport-neutral protocol, streaming, validation, routing, prompts, host functions, and MEAI middleware.
  - Create `src/Surfacekraft.IntelligentUi.Hosting.AgUi` holding `IntelligentUiWidgetAguiAgent`, `IntelligentUiAguiAgent`, `IntelligentUiSurfaceEmitter`, `IIntelligentUiRunObserver`, `MapIntelligentUiSandboxEndpoints`, and `AddIntelligentUiHosting`.
  - Refactor `src/Surfacekraft.McpApps` to remove `<FrameworkReference Include="Microsoft.AspNetCore.App" />` and `Surfacekraft.A2ui.Hosting.AgUi`, leaving transport-neutral protocol, CSP/policy, confirmation store, resource cache, `McpClientAppHostBackend`, `McpAppToolWrapper`, and MEAI middleware — completely independent of `Surfacekraft.A2ui.*`.
  - Create `src/Surfacekraft.McpApps.Hosting.AgUi` holding `McpAppAguiBridgeAgent`, `McpAppSurfaceEmitter`, `IMcpAppBridgeObserver`, `MapMcpAppHostEndpoints`, and `AddMcpAppsHosting`.
  - Register all new projects/folders in `Surfacekraft.slnx`, `CodebaseConventionTests.cs`, `CodeAnalyzerPlaygroundTests.cs`, and `scripts/Verify-NuGetPackages.ps1`, and update Playground + getting-started sample project references.

- [x] **2.2 Implement the AOT-safe tool-call delta adapter/plugin system (`Surfacekraft.Abstractions`)**
  - Implement `ToolArgsDeltaContent`, `IToolArgsDeltaExtractor`, `IToolArgsDeltaExtractorFactory`, `CompositeToolArgsDeltaExtractor`, `ToolArgsDeltaExtractorBuilder`, `JsonElementToolArgsDeltaExtractor`, and `AddSurfacekraftToolArgsDeltaExtractor(...)` DI helpers in `Surfacekraft.Abstractions`.
  - Refactor `OpenAiToolArgsDeltaExtractor` in `Surfacekraft.IntelligentUi` to implement `IToolArgsDeltaExtractor` (and remove duplicate `IntelligentUiToolArgsDeltaContent` / `IIntelligentUiToolArgsDeltaExtractor` types cleanly since there are no external consumers yet).
  - Add unit tests covering direct pass-through, stateless/stateful builder plugins, composite dispatch, and `JsonElementToolArgsDeltaExtractor` across OpenAI, Anthropic, Gemini, and Bedrock JSON fixtures.

- [x] **2.3 `UseIntelligentUi(...)` (`IntelligentUiChatClient : DelegatingChatClient` in `Surfacekraft.IntelligentUi`)**
  - Implement `IntelligentUiChatClient`, `IntelligentUiChatClientOptions`, and `ChatClientBuilderExtensions.UseIntelligentUi(...)`.
  - Emit typed `AIContent` items on `ChatResponseUpdate`:
    - `IntelligentUiDeltaContent` (progressive `initialHeight`, `placeholderMessages`, `css`, chunked `html`, `jsFunctions`, `jsExpressions`, completion flags)
    - `IntelligentUiPayloadContent` (final assembled `IntelligentUiPayload`)
    - `IntelligentUiValidationContent` (static guardrail findings `IUI001`–`IUI007`)
  - Refactor `IntelligentUiWidgetAguiAgent` (in `Surfacekraft.IntelligentUi.Hosting.AgUi`) to sit cleanly on top of `IntelligentUiChatClient` (matching `A2uiAguiAgent` → `A2uiChatClient`).
  - Add unit tests verifying pure `IChatClient` streaming, buffered fallback, and validation retries without ASP.NET Core.

- [x] **2.4 `UseMcpApps(...)` (`McpAppsChatClient : DelegatingChatClient` in `Surfacekraft.McpApps`)**
  - Implement `McpAppsChatClient`, `McpAppsChatClientOptions`, and `ChatClientBuilderExtensions.UseMcpApps(...)`.
  - Emit typed `AIContent` items directly on `ChatResponseUpdate`:
    - `McpAppToolInputPartialContent` (streamed partial tool arguments)
    - `McpAppLaunchContent` (validated `McpAppInvocationRecord` + `toolInput`)
    - `McpAppResultContent` (`appId`, `toolResult`, `isError`, `errorMessage`)
  - Bridge cleanly into `McpAppAguiBridgeAgent` (in `Surfacekraft.McpApps.Hosting.AgUi`) while allowing non-AG-UI hosts to consume MCP App events directly from `IChatClient.GetStreamingResponseAsync(...)`.
  - Add unit tests verifying pure `IChatClient` MCP App streaming and fallback with no ASP.NET Core host.

- [x] **2.5 Live `ui/notifications/tool-input-partial` & early `ui://` resource pre-fetch**
  - Use `CompositeToolArgsDeltaExtractor` inside `UseMcpApps` / `McpAppAguiBridgeAgent` to detect an in-flight call to a UI-linked MCP tool before `FunctionInvokingChatClient` executes it.
  - Trigger asynchronous `ui://` resource pre-fetching immediately, emit an initial `mcp-app` `ACTIVITY_SNAPSHOT` with `status: "streaming_input"`, and stream `ACTIVITY_DELTA` updates for partial `toolInput` → forwarded by Playground `jsonrpc-bridge.ts` as SEP-1865 `ui/notifications/tool-input-partial`.
  - Add integration tests verifying `tool-input-partial` → `tool-input` → `tool-result` ordering.

---

## Phase 3 — Unified OpenTelemetry Diagnostics & Run Observers (P1)

Match the observability depth of `A2uiDiagnostics`, `A2uiChatDiagnostics`, and `IA2uiAguiRunObserver`.

- [x] **3.1 `IntelligentUiDiagnostics` (`ActivitySource` & `Meter` `"Surfacekraft.IntelligentUi"`)**
  - Add spans and metrics:
    - `intelligent_ui.routing.duration` (histogram, ms) and `intelligent_ui.routing.decisions` (counter by `mode`, `visualization`, `source`)
    - `intelligent_ui.widget.duration` (histogram, ms) and `intelligent_ui.widget.generations` (counter by `transport: streamed|buffered`, `outcome`)
    - `intelligent_ui.validation.issues` (counter by `code`, `severity`) and `intelligent_ui.widget.retries` (counter)
  - Add `[LoggerMessage]` source-generated structured logging matching `A2uiChatDiagnostics`.

- [x] **3.2 `McpAppDiagnostics` (`ActivitySource` & `Meter` `"Surfacekraft.McpApps"`)**
  - Add spans and metrics:
    - `mcp_apps.resource.load.duration` (histogram, ms) and `mcp_apps.resource.loads` (counter by `cache: hit|miss`, `delivery: inline|lazy`, `outcome`)
    - `mcp_apps.validation.issues` (counter by `code`, `severity`)
    - `mcp_apps.bridge.requests` (counter by `method: tools/call|resources/read|context`, `decision: allow|confirm|deny`, `server`, `tool`)
  - Add `[LoggerMessage]` source-generated structured logging.

- [x] **3.3 Run observers & Aspire `ServiceDefaults` integration**
  - Add `IIntelligentUiRunObserver` (in `Surfacekraft.IntelligentUi.Hosting.AgUi`) and `IMcpAppBridgeObserver` (in `Surfacekraft.McpApps.Hosting.AgUi`), mirroring `IA2uiAguiRunObserver`, for per-run custom AG-UI telemetry or audit hooks.
  - Expose shared source/meter name constants in `Surfacekraft.Abstractions` (`SurfacekraftDiagnostics.AllActivitySourceNames`, `AllMeterNames`) and register them in `samples/Surfacekraft.A2ui.ServiceDefaults/Extensions.cs`.
  - Wire observer telemetry into Playground's `Run` tab so routing decisions, Intelligent UI validation findings, and MCP App bridge decisions appear alongside A2UI spans.
  - Add `OpenTelemetry.Exporter.InMemory` tests verifying emitted activities and metric measurements for both packages.

---

## Phase 4 — Unified Multi-Rail Orchestration & Catalog-Aware Routing (P2)

Eliminate ad-hoc rail subclasses and make Text, A2UI, Intelligent UI, and MCP Apps compose cleanly behind one router and agent.

- [x] **4.1 Automatic `A2uiCatalogSummaryBuilder`**
  - Add `A2uiCatalogSummaryBuilder.Build(A2uiCatalog, int maxChars = 1500)` in `Surfacekraft.A2ui.AgentSdk` (or `Surfacekraft.IntelligentUi.Hosting.AgUi`) producing a deterministic, token-budgeted capability summary from any `A2uiCatalog` (catalog ID, component names grouped by capability/category, available macros) so `IntelligentUiAguiAgent` automatically informs `IPresentationRouter` about custom and SourceGenerator catalogs without hand-written strings.
  - Add unit tests covering `BasicCatalog`, custom catalogs, and token-budget truncation.

- [x] **4.2 Configurable & catalog-driven `JevPresentationRouter` mapping**
  - Replace the hardcoded `"table" => PresentationMode.A2ui` switch in `JevPresentationRouter` with `JevPresentationRouterOptions.VisualizationModeMap` (preserving current behavior as default, plus a catalog-aware helper routing `bar_chart`/`line_chart`/`map`/`dashboard` to A2UI when the active catalog supports those components).
  - Add unit tests for custom and catalog-derived mappings.

- [x] **4.3 First-class MCP Apps awareness in `PresentationRoutingContext` & `IntelligentUiAguiAgent`**
  - Extend `PresentationRoutingContext` with `IReadOnlyList<McpAppRoutingToolHint> AvailableMcpAppTools` (name, description, serverName) and add `PresentationMode.McpApp` (with wire name `"mcp_apps"` and explicit rail values `"mcp-apps"` / `"mcp_apps"`).
  - Update `ChatClientPresentationRouter` prompt and parser to select `"mcp_apps"` when a connected MCP App tool directly satisfies the user's request.
  - Add `McpAppCollisionPolicy` (`SuppressSecondaryUi`, `AllowBoth`, `PreferMcpApp`) and optional tool-first MCP App rail configuration to `IntelligentUiAguiAgentOptions` so a turn that triggers an MCP App during A2UI or Intelligent UI execution does not double-render duplicate UIs unless configured to `AllowBoth`.
  - Add unit and ASP.NET Core `TestServer` integration tests covering all 4 rails (`text`, `a2ui`, `intelligent-ui`, `mcp-apps`) and collision policies.

- [x] **4.4 Simplify `PlaygroundIntelligentUiAgent`**
  - Delete the duplicated `RunMcpAppsStreamingAsync` loop in `samples/Surfacekraft.A2ui.Playground/Agent/PlaygroundIntelligentUiAgent.cs` and configure the unified `IntelligentUiAguiAgent` directly with `A2uiCatalogSummaryBuilder` and active MCP App tool hints.
  - Update `IntelligentUiPlaygroundTests` and `McpAppsPlaygroundTests` to verify auto-routing into `mcp-apps` and collision suppression.

---

## Phase 5 — Turnkey MCP Apps Client Backend & Full SEP-1865 Lifecycle (P2)

Eliminate host boilerplate for connecting `ModelContextProtocol.Client.McpClient` instances and complete the SEP-1865 bridge contract.

- [x] **5.1 Built-in `McpClientAppHostBackend` & `ui://` resource caching (`Surfacekraft.McpApps`)**
  - Ship `IMcpAppResourceCache` (`InMemoryMcpAppResourceCache` with configurable sliding/absolute TTL, max entries, and explicit invalidation on MCP `notifications/resources/list_changed`).
  - Ship `McpClientAppHostBackend` + `AddMcpAppClient(...)` DI registration wrapping one or more `McpClient` connections:
    - Advertises `McpAppMetadataReader.CreateClientCapabilities()` automatically.
    - Discovers tools, parses `_meta.ui` + annotations, separates model-visible tools (`IsVisibleToModel`) from app-callable tools (`IsVisibleToApp`), and wraps UI-linked tools with `McpAppToolWrapper`.
    - Serves cached `ui://` HTML snapshots and arbitrary text/binary `resources/read` payloads with `McpAppHostOptions.AllowLoopbackHttpCsp` applied consistently.
  - Refactor Playground's `McpServerRegistryService` & `McpClientFactory` to delegate MCP Apps tool/resource mediation to the shared SDK helpers.

- [x] **5.2 End-to-end `ui/update-model-context` loop**
  - Add `IMcpAppModelContextStore` (`InMemoryMcpAppModelContextStore`, keyed by `(threadId, appId)` with `McpAppBridgePolicy.MaxModelContextChars` truncation and sliding TTL) in `Surfacekraft.McpApps`.
  - Add `POST {prefix}/context` to `McpAppEndpointExtensions` in `Surfacekraft.McpApps.Hosting.AgUi` (validating `appId`, session ownership, `McpAppBridgePolicy.AllowModelContextUpdates`, and max char budget).
  - Wire `AguiConversationInspector` (and `A2uiAguiAgent` / `IntelligentUiAguiAgent` / `UseMcpApps`) to include active MCP App model context snapshots in subsequent turn prompts so the LLM sees user interactions performed inside mounted MCP Apps.
  - Wire `onModelContextUpdate` in Playground's `ClientApp/src/components/mcp-apps/mcp-app-renderer.tsx` to `POST /api/mcp-apps/context` and verify multi-turn context propagation end-to-end.

- [x] **5.3 Complete SEP-1865 host lifecycle & rich `hostContext`**
  - Add constants and typed DTOs to `McpAppConstants` / `Surfacekraft.McpApps` for:
    - `ui/request-display-mode` (`inline`, `fullscreen`, `pip`)
    - `ui/notifications/tool-cancelled` (emitted when `ActiveRunRegistry` cancels an in-flight tool call)
    - `ui/notifications/teardown` (sent before destroying an iframe)
    - Rich `hostContext` payload in `ui/initialize` and `ui/notifications/host-context-changed` (`theme`, `locale`, `timeZone`, `displayMode`, `availableDisplayModes`, `containerDimensions`, `styles.variables`).
  - Implement display-mode toggling (`inline` / `fullscreen`), `tool-cancelled`, `teardown`, and rich `hostContext` in Playground's `jsonrpc-bridge.ts` and `mcp-app-renderer.tsx`.

---

## Phase 6 — Intelligent UI Hardening, Typed Host Functions & Self-Healing (P3)

Bring Intelligent UI's security, host interactivity, and error-recovery capabilities up to production strength.

- [x] **6.1 Server-side `IntelligentUiCspOptions` & CDN allowlist validation (`IUI007`)**
  - Add `IntelligentUiCspOptions` & `IntelligentUiCspBuilder` in `Surfacekraft.IntelligentUi` defining approved script/style/img/font/connect CDN origins and importmap pins (defaulting to the current curated set: `esm.sh`, `cdn.jsdelivr.net`, `cdnjs.cloudflare.com`, `unpkg.com`).
  - Include compiled CSP & importmap policy metadata on `open-generative-ui` `ACTIVITY_SNAPSHOT` payloads (optional/backwards-compatible) so clients do not have to hardcode diverging policies in TypeScript.
  - Extend `IntelligentUiValidator` with **`IUI007`** (Warning or configurable Error): detects `<script src="...">`, `<link href="...">`, `import(...)`, or `fetch("https://...")` targeting origins outside `IntelligentUiCspOptions`.
  - Add unit tests for `IUI007` and `IntelligentUiCspBuilder`.

- [x] **6.2 Typed host `sandboxFunctions` registry & mediated endpoint**
  - Add `IntelligentUiHostFunction` (name, description, JSON schema, `ReadOnlyHint`, `DestructiveHint`, handler delegate) and `IntelligentUiHostFunctionRegistry` + `IntelligentUiHostFunctionPolicy` (reusing the same deny-by-default + server-issued confirmation token pattern as `McpAppBridgePolicy`) in `Surfacekraft.IntelligentUi`.
  - Automatically advertise registered host functions in `IntelligentUiPrompts.BuildSystemInstructions(...)` (and `open-generative-ui` snapshot metadata) so the LLM knows exact `Websandbox.connection.remote.<fn>(args)` signatures.
  - Add `MapIntelligentUiSandboxEndpoints(routePrefix = "/api/intelligent-ui")` (`POST {prefix}/invoke`) in `Surfacekraft.IntelligentUi.Hosting.AgUi`, and wire Playground's `intelligent-ui-renderer.tsx` to bridge registered server functions alongside client-side `sendPrompt` / `openLink` with inline confirmation UI for non-read-only functions.

- [x] **6.3 Streaming-safe validation retry & structured runtime error repair**
  - Add `IntelligentUiWidgetAguiAgentOptions.RetryOnStreamedValidationError` (default `false`; opt-in `true`): when a streamed call finishes with critical `IUI001`–`IUI004` / `IUI007` errors and `MaxValidationRetries > 0`, automatically re-prompt the model with the exact validation findings and emit a replacement `ACTIVITY_SNAPSHOT` (`Replace = true`) on the same activity `messageId`.
  - Formalize a structured `forwardedProps.intelligentUi.runtimeError` contract (`widgetMessageId`, `errorMessage`, `sourceSnippet`) consumed by `IntelligentUiWidgetAguiAgent` to craft targeted repair prompts, and update Playground's `"Ask agent to fix"` button in `intelligent-ui-renderer.tsx` to use it.

- [x] **6.4 Multi-turn widget continuity**
  - Add optional lightweight metadata (`title`, `summary`, `libraries`) to `IntelligentUiPayload` / `generateSandboxedUi` schema (non-breaking, optional fields) so `AguiConversationInspector.BuildConversationSummary` produces descriptive summaries (`[Rendered interactive widget: "Compound Interest Calculator"]`) instead of opaque placeholders.
  - Add opt-in `IntelligentUiWidgetAguiAgentOptions.RecallPriorWidgetSourceOnEdit` (with configurable `MaxPriorWidgetSourceChars`, default disabled or capped at 8 KiB) so explicit follow-up widget edits can reference the prior widget's HTML/CSS/JS cleanly.

---

## Phase 7 — Multi-Provider Adapter Recipes, Agent Framework & A2A Interop, Docs & Verification (P3)

Complete ecosystem coverage across LLM providers, Microsoft Agent Framework, A2A, samples, and documentation without shipping vendor-specific NuGet packages.

- [x] **7.1 Multi-provider plugin validation & recipes (zero extra NuGet packages)**
  - Verify `CompositeToolArgsDeltaExtractor` + `ToolArgsDeltaExtractorBuilder` + `JsonElementToolArgsDeltaExtractor` end-to-end with realistic streaming test fixtures for **OpenAI** (Chat Completions + Responses API), **Anthropic** (`content_block_start` / `input_json_delta` / `content_block_stop`), **Google Gemini** (`functionCall`), and **AWS Bedrock** (`contentBlockStart` / `contentBlockDelta` / `contentBlockStop`), plus buffered `FunctionCallContent` fallback.
  - Document copy-ready 15-line `AddSurfacekraftToolArgsDeltaExtractor(...)` recipes for Anthropic, Gemini, and Bedrock in `docs/intelligent-ui.md` and `docs/mcp-apps.md`.

- [x] **7.2 Multi-rail `Surfacekraft.A2ui.AgentSdk.AgentFramework` integration**
  - Add `SurfacekraftAgentBuilder` (or fluent `.WithIntelligentUi(...)`, `.WithMcpApps(...)`, `.WithPresentationRouter(...)` extensions on `A2uiAgentBuilder`) so Microsoft Agent Framework apps can compose all three rails from one builder.
  - Extend subagent mapping (`A2uiSubagentMap` / `SurfacekraftSubagentMap`) to preserve and route Intelligent UI widget and MCP App outputs returned by subagents without surface ID collisions.
  - Add unit tests in `Surfacekraft.A2ui.AgentSdk.AgentFramework.Tests`.

- [x] **7.3 Multi-rail `Surfacekraft.A2ui.AgentSdk.A2a` integration**
  - Add A2A AgentCard extension descriptors and negotiation helpers for Open Intelligent UI and MCP Apps alongside `A2uiA2a.GetA2uiAgentExtension(...)`.
  - Add typed A2A data part helpers (`IntelligentUiDataPart`, `McpAppDataPart`, MIME type constants, detection predicates) so remote A2A agents can exchange all three UI protocols cleanly.
  - Add unit tests in `Surfacekraft.A2ui.AgentSdk.A2a.Tests`.

- [x] **7.4 Samples & documentation updates**
  - Add a minimal non-AG-UI getting-started sample (`09-MultiRailChatClient`) demonstrating `IChatClient` + `.UseA2ui()` / `.UseIntelligentUi()` / `.UseMcpApps()` directly in a console host without ASP.NET Core.
  - Update `07-IntelligentUiServer` and `08-McpAppsServer` to showcase `A2uiCatalogSummaryBuilder`, `McpClientAppHostBackend`, `ui/update-model-context`, `CopilotKitRuntimeOptions.McpAppsEnabled`, and the `*.Hosting.AgUi` packages.
  - Update `docs/supported-protocols.md`, `docs/intelligent-ui.md`, `docs/mcp-apps.md`, `docs/extensions-ai.md`, `docs/hosting-agui-and-copilotkit.md`, `docs/observability.md`, `docs/agents-a2a-and-rpc.md`, `README.md`, and `site/` navigation.

- [x] **7.5 End-to-end verification** *(live smoke ran against real `gpt-6.2-sol` Responses API in static Production mode + Edge browser; `status: "streaming_input"` + `/partialToolInputJson` deltas verified live in task `srdx`; `pip` has no host toggle button in the demo UI)*
  - `dotnet build Surfacekraft.slnx -c Release` (`0` warnings, `0` errors).
  - `dotnet test --solution Surfacekraft.slnx -c Release --no-build` (all unit, `TestServer`, convention, and OTel tests passing).
  - `dotnet pack Surfacekraft.slnx -c Release --no-build -o ./artifacts/packages` + `./scripts/Verify-NuGetPackages.ps1 -PackagesDirectory ./artifacts/packages` (verifying deterministic builds, SourceLink, trim/AOT cleanliness, XML docs, and consumer smoke test for every package).
  - `pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp typecheck` & `build:static`, plus `pnpm --dir site build`.
  - Live headless browser CDP smoke verification against the static Playground covering: confirmation challenge token flow, `ui/update-model-context` round-trip, `tool-input-partial`, `inline`/`fullscreen` display modes, `auto` routing across all 4 rails, `sandboxFunctions` invocation, and `Run` tab telemetry.

---

## Confirmed Decisions & Remaining Choices

### Confirmed from Review Round 1
1. **Package naming & layering (Phase 2.1):** Align directly with A2UI naming — `Surfacekraft.IntelligentUi` and `Surfacekraft.McpApps` become the pure, transport-neutral `Microsoft.Extensions.AI` packages (zero ASP.NET Core), and AG-UI hosting moves to `Surfacekraft.IntelligentUi.Hosting.AgUi` and `Surfacekraft.McpApps.Hosting.AgUi`.
2. **Provider delta streaming (Phases 2.2 & 7.1):** Use the AOT-safe `IToolArgsDeltaExtractor` / `ToolArgsDeltaExtractorBuilder` plugin architecture plus built-in `JsonElementToolArgsDeltaExtractor` and `OpenAiToolArgsDeltaExtractor` — no additional per-vendor NuGet packages.

### Open Decisions to Confirm
1. **Shared abstractions package name (Phase 2.1):** Proposed **`Surfacekraft.Abstractions`** (keeps `Surfacekraft.McpApps` independent of `Surfacekraft.A2ui.*` and avoids conflating Surfacekraft-specific contracts with `Microsoft.Extensions.AI.*`). Alternative names if preferred: `Surfacekraft.Core` or `Surfacekraft.Protocols`.
2. **Execution cadence:** Ship **Phases 1–3** first and verify full build/test/pack/CDP smoke before starting **Phases 4–5**, then **Phases 6–7** (recommended), or execute all 7 phases continuously.

## Risks & Mitigations

| Risk | Mitigation |
| --- | --- |
| Moving AG-UI hosting into `*.Hosting.AgUi` breaks internal Playground/sample/test references or `CodebaseConventionTests` | Update all sample/test `.csproj` references, register new consumer-flattened folders in `CodebaseConventionTests.cs`, and run `CodebaseConventionTests` + `Verify-NuGetPackages.ps1` immediately after Phase 2.1 |
| Confirmation token UX regressions in Playground or external clients | Return clear structured JSON errors (`token_required`, `token_expired`, `arguments_mismatch`) and test full approve/deny/retry/tamper flows in both `TestServer` and live CDP |
| `ui/notifications/tool-input-partial` racing with `ui/initialize` in guest iframes | Buffer latest partial/final `toolInput` in `jsonrpc-bridge.ts` until `ui/notifications/initialized` arrives, matching existing `tool-result` buffering |
| Vendor SDK raw update shapes changing across Anthropic/Gemini/Bedrock releases | Keep vendor-typed adapters strictly user-registered via `ToolArgsDeltaExtractorBuilder` (zero preview vendor deps in `Directory.Packages.props`), backed by `JsonElementToolArgsDeltaExtractor` and automatic buffered `FunctionCallContent` fallback |
| `CodeAnalyzerPlaygroundTests` hardcoding solution project count (`30`) | Update the expected project count and project-name assertions whenever new `src/` or `tests/` projects are added to `Surfacekraft.slnx` |

---

## Review follow-ups (open)

- [x] Standards defects: bounded stores (BoundedExpiringMap), host-function token cap + session binding, error-message leaks, session-mismatch oracle, RequireSessionBinding, bridge producer cancellation, observer isolation.
- [ ] Commit-message convention: breaking changes in `e5b55d9` / `fd665f1` lack `!`/`BREAKING CHANGE:`; `bcdfc38` is typed `feat` instead of `fix` (needs a history rewrite or a PR-title fix).
- [x] Remaining spec gap: 7.5 live browser + HTTP smoke ran against `gpt-6.2-sol` (Responses API). Fixed `IntelligentUiAguiAgent.RunDirectChatStreamingAsync` dropping `ui/update-model-context` on `text` and `mcp_apps` rails (`7a16623`), and wired `.UseMcpApps()` + outer `McpAppEventContext` forwarding in Playground (`srdx`) with live `streaming_input` -> `/partialToolInputJson` -> `loading` -> `ready` verification on both cold and warm runs. Verified: 4-rail `auto` routing (`text`, `a2ui`, `intelligent-ui` streamed with 55 deltas, `mcp-apps`), confirmation token `202` -> `200` -> `403` replay + destructive `kill_flag` dialog in browser, `ui/update-model-context` round-trip (`POST /api/mcp-apps/context` 200 -> follow-up recalled `zebra-canary-777` at 37%), `hostContext.styles.variables` + `["inline","fullscreen","pip"]`, fullscreen + Escape exit, `getPlaygroundInfo` 200, and Monitor-tab `iui:widget` / `Routed to MCP Apps` timeline events. *(Not exercised live: `pip` mode toggle, which has no host UI button in the demo app.)*
