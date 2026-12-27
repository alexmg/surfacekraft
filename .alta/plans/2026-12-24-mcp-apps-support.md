---
title: Add MCP Apps Support to Surfacekraft
status: done
created: 2026-12-24
summary: Add an optional Surfacekraft.McpApps package (building on ModelContextProtocol.Extensions.Apps), a deterministic AG-UI host bridge with strict tools/call mediation, a sample server, and a Playground iframe JSON-RPC renderer reusing the existing sandbox boundary.
---

# Add MCP Apps Support to Surfacekraft

## Goal & Architectural Positioning

Add **MCP Apps** (**SEP-1865**, capability `io.modelcontextprotocol/ui`, `ui://` resources, MIME `text/html;profile=mcp-app`) as a third, optional companion rail alongside A2UI and Intelligent UI — without adding MCP SDK dependencies to `Surfacekraft.A2ui.*` or `Surfacekraft.IntelligentUi`:

| Dimension | A2UI (`Surfacekraft.A2ui.*`) | Intelligent UI (`Surfacekraft.IntelligentUi`) | MCP Apps (`Surfacekraft.McpApps`) |
| --- | --- | --- | --- |
| **Who authors the UI** | Model (declarative, catalog-bound) | Model (freeform HTML/CSS/JS) | MCP server developer (pre-built, versioned app) |
| **How it activates** | Agent/router emits Express or DirectJson | Agent/router calls `generateSandboxedUi` | **Deterministic** — tool carries `_meta.ui.resourceUri` (`ui://...`) |
| **Where it renders** | Native host component tree | Sandboxed `<iframe>` | Sandboxed `<iframe>` with declared `_meta.ui.csp` & permissions |
| **Bridge protocol** | Typed `Event(...)` & client functions | Nonce `postMessage` (`sendPrompt`, `openLink`) | **MCP JSON-RPC over `postMessage`** (`ui/initialize`, `tools/call`, `resources/read`, `ui/message`, `ui/open-link`, `ui/update-model-context`, `ui/notifications/*`) |
| **Primary strength** | Native design system, schema-safe, multi-turn in-place edits | Unlimited bespoke visuals for one-off prompts | Zero UI token cost, deterministic/reviewed apps, reusable across MCP hosts |

### Package Strategy

| Package / Project | Responsibility | Key Dependencies |
| --- | --- | --- |
| `src/Surfacekraft.A2ui.Hosting.AgUi` *(minor extend)* | Add `McpAppActivityType` (`"mcp-app"`) and concise history summarization in `AguiConversationInspector` without polluting A2UI prior-surface lookup | Existing |
| `src/Surfacekraft.McpApps` *(new, packable)* | Server authoring helpers wrapping `ModelContextProtocol.Extensions.Apps`, `_meta.ui` + legacy `_meta["ui/resourceUri"]` normalization, CSP/permission policy validation, `McpAppBridgePolicy`, `McpAppToolWrapper : DelegatingAIFunction`, `McpAppSurfaceEmitter`, and ASP.NET Core mediated host endpoints | `ModelContextProtocol.Extensions.Apps`, `Surfacekraft.A2ui.Hosting.AgUi`, `Microsoft.Extensions.AI` |
| `tests/Surfacekraft.McpApps.Tests` *(new)* | Unit and ASP.NET Core `TestServer` integration tests for metadata parsing, CSP building, wrapper interception/fallback, bridge authorization, and AG-UI event emission | `Surfacekraft.McpApps`, xUnit v3, AwesomeAssertions |
| `samples/getting-started/08-McpAppsServer` *(new)* | Minimal runnable MCP server + AG-UI host demonstrating `McpAppUiAttribute`, a `ui://` mini-app, and progressive fallback | `Surfacekraft.McpApps`, `ModelContextProtocol.AspNetCore` |
| `samples/Surfacekraft.A2ui.Playground` *(extend)* | Discover `_meta.ui.resourceUri` in `McpClientFactory`, proxy mediated RPC calls, refactor shared iframe sandbox helpers, and render `mcp-app` activities via JSON-RPC `postMessage` | `Surfacekraft.McpApps` |

### Key Design Decisions

1. **Build on official `ModelContextProtocol.Extensions.Apps`:** Do not reinvent MCP Apps constants, attributes (`McpAppUiAttribute`), or models (`McpUiResourceMeta`, `McpUiToolMeta`, `McpUiResourceCsp`, `McpUiResourcePermissions`, `McpUiToolVisibility`, `McpUiClientCapabilities`). Align `ModelContextProtocol` (`2.4.0` currently in `Directory.Packages.props`) with `ModelContextProtocol.Extensions.Apps` (latest `2.5.0` — verify compatibility and AOT warnings during Phase 1).
2. **Keep core packages lean & isolated:** All MCP Apps dependencies live inside `Surfacekraft.McpApps` (never in `Surfacekraft.A2ui.AgentSdk`, `Surfacekraft.A2ui.Extensions.AI`, or `Surfacekraft.IntelligentUi`). Maintain `IsTrimmable` and `IsAotCompatible` compliance.
3. **Deterministic activation — no new LLM router rail:** Do **not** add an MCP Apps mode to `IPresentationRouter`. Whenever an invoked MCP tool declares a valid `ui://` resource URI (via `_meta.ui.resourceUri` or legacy `_meta["ui/resourceUri"]`), `McpAppToolWrapper` emits an `mcp-app` activity alongside the normal tool result. Hosts without `io.modelcontextprotocol/ui` support gracefully receive the standard text/JSON tool result.
4. **Tighter, deny-by-default security model:** Unlike Intelligent UI's narrow `sendPrompt` / `openLink` callbacks, MCP Apps can request `tools/call`, `resources/read`, `ui/message`, and `ui/update-model-context`. Enforce:
   - Never grant `allow-same-origin` on the iframe (`sandbox="allow-scripts"` only).
   - Compile strict CSP headers from `_meta.ui.csp` (`connectDomains`, `resourceDomains`), rejecting wildcards and non-HTTP(S) schemes unless explicitly allowed by host policy.
   - Gate `tools/call` and `resources/read` through `McpAppBridgePolicy` (scoped to the owning MCP server by default, explicit allowlist / opt-in for non-read-only tools).
   - Validate `ui/open-link` URLs to `https://` only and clamp `ui/notifications/size-changed` heights to `[50, 4000]` px.
5. **Reuse the Playground iframe sandbox shell:** Extract shared frame creation, height clamping, CSP helpers, and CSS theme token injection from `ClientApp/src/components/intelligent-ui/` into `ClientApp/src/components/sandbox/` so Intelligent UI and MCP Apps share one audited isolation boundary.

---

## Phase 1 — Core `Surfacekraft.McpApps` Package & Server Authoring

- [x] **1.1 Add `ModelContextProtocol.Extensions.Apps` to Central Package Management**
  - Bumped `ModelContextProtocol` to `2.5.0` and added `ModelContextProtocol.AspNetCore 2.5.0` and `ModelContextProtocol.Extensions.Apps 2.5.0` in `Directory.Packages.props`.
  - Suppressed experimental `MCPEXP003` in projects intentionally opting into `ModelContextProtocol.Extensions.Apps`.

- [x] **1.2 Scaffold `Surfacekraft.McpApps` & `Surfacekraft.McpApps.Tests`**
  - Created `src/Surfacekraft.McpApps` + `README.md` and `tests/Surfacekraft.McpApps.Tests`, registered both in `Surfacekraft.slnx`, `CodebaseConventionTests.cs`, `CodeAnalyzerPlaygroundTests.cs` (`27` → `30`), and `scripts/Verify-NuGetPackages.ps1` (all 9 NuGet packages + consumer smoke test).

- [x] **1.3 Metadata normalization, CSP builder & validator (`src/Surfacekraft.McpApps/Protocol/`)**
  - Implemented `McpAppConstants`, `McpAppValidationSeverity`, `McpAppValidationIssue`, `McpAppToolMetadata`, `McpAppResourceMetadata`, `McpAppMetadataReader`, `McpAppCspBuildResult`, `McpAppCspBuilder`, and `McpAppResourceBuilder` using direct AOT-safe `JsonObject` / `JsonElement` serialization (`McpAppsJsonContext` is internal in `ModelContextProtocol.Extensions.Apps 2.5.0`, and `McpApps.GetUiCapability` inspects `JsonElement` in `ClientCapabilities.Extensions`).

- [x] **1.4 Unit tests for Phase 1**
  - Added `McpAppProtocolTests` verifying nested/legacy `_meta`, `McpApps.GetUiCapability` round-trip, CSP sanitization, permissions allowlist, `ui/open-link`, height clamping, and `MCPAPP001`–`MCPAPP005`.

---

## Phase 2 — Host / AG-UI Bridge & Mediated RPC

- [x] **2.1 AG-UI history helper (`Surfacekraft.A2ui.Hosting.AgUi`)**
  - Added `AguiConversationInspector.McpAppActivityType` (`"mcp-app"`) and concise history summarization + test coverage in `A2uiHostingUnitTests`.

- [x] **2.2 `McpAppSurfaceEmitter`, `McpAppBridgePolicy` & `McpAppToolWrapper` (`src/Surfacekraft.McpApps/Hosting/`)**
  - Implemented `McpAppBridgeDecisionKind`, `McpAppBridgeDecision`, `McpAppToolCallRequestContext`, `McpAppBridgePolicy`, `McpAppResourceSnapshot`, `McpAppInvocationRecord`, `McpAppToolDescriptor`, `McpAppToolExecutionResult`, `IMcpAppHostBackend`, `IMcpAppHostRegistry`, `InMemoryMcpAppHostRegistry`, `McpAppHostOptions`, `McpAppEventContext`, `McpAppSurfaceEmitter` (delegating to `A2uiSurfaceEmitter.WrapEvent`), `McpAppToolWrapper`, `McpAppAguiBridgeAgent`, and `McpAppServiceCollectionExtensions.AddMcpAppsHosting`.

- [x] **2.3 ASP.NET Core mediated host endpoints**
  - Implemented `McpAppEndpointExtensions.MapMcpAppHostEndpoints` (`GET /resource`, `POST /tools/call`, `POST /resources/read`).

- [x] **2.4 Integration tests for Phase 2**
  - Added `McpAppBridgePolicyTests` and `McpAppAguiBridgeIntegrationTests` (ASP.NET Core `TestServer` SSE + mediated endpoints + fallback).

---

## Phase 3 — Getting-Started Sample (`08-McpAppsServer`)

- [x] **3.1 Create `samples/getting-started/08-McpAppsServer`**
  - Added `WeatherAppTools`, `WeatherAppResources`, `Program.cs`, `08-McpAppsServer.csproj`, and `README.md` exposing `/mcp` with `McpAppUiAttribute` (`ui://demo/weather-card.html`), read-only `get_weather`, and confirmation-gated `set_weather_alert`; registered in `Surfacekraft.slnx` and `samples/getting-started/README.md`.

---

## Phase 4 — Playground Integration (`samples/Surfacekraft.A2ui.Playground`)

- [x] **4.1 Backend MCP client & bridge wiring**
  - Updated `McpClientFactory`, `IMcpClientHandle`, `McpDiscoveredTool`, `McpToolInfo`, `McpEndpointExtensions`, `McpServerRegistryService` (`IMcpAppHostBackend` + `McpAppToolWrapper`), and `Program.cs` (`AddMcpAppsHosting`, `McpAppAguiBridgeAgent`, `MapMcpAppHostEndpoints`, `mcpAppsEnabled: true` on `/api/agui/info`).
  - Added `McpAppsPlaygroundTests`.

- [x] **4.2 Extract shared sandbox primitives (`ClientApp/src/components/sandbox/`)**
  - Created `sandbox/sandbox-utils.ts` (`clampReportedHeight`, `validateSafeHttpsUrl`, `createIsolatedSandboxIframe`, `injectIntoHtmlHead`) and updated `intelligent-ui/sandbox-frame.ts` to share it.

- [x] **4.3 MCP Apps renderer & JSON-RPC `postMessage` bridge (`ClientApp/src/components/mcp-apps/`)**
  - Created `schema.ts`, `jsonrpc-bridge.ts`, and `mcp-app-renderer.tsx` (`mcpAppRenderer`, inline confirmation UI for `202 confirmation_required`, live design-system + light/dark CSS token syncing) and wired into `providers.tsx`, `turns.ts`, and `thread.tsx`.

---

## Phase 5 — Docs, Packaging & End-to-End Verification

- [x] **5.1 Documentation**
  - Created `docs/mcp-apps.md`, registered in `site/src/content.config.ts`, `site/astro.config.mjs`, and `Surfacekraft.slnx`, expanded `docs/intelligent-ui.md` comparison table to all 3 rails, and updated `docs/README.md`, `README.md`, and `PRODUCT.md`.

- [x] **5.2 Verification**
  - `dotnet build Surfacekraft.slnx -c Release` (`0` errors, 1 pre-existing Aspire warning).
  - `dotnet test --solution Surfacekraft.slnx -c Release --no-build` (`Passed: 1983, Failed: 0, Skipped: 0`).
  - `dotnet pack` + `./scripts/Verify-NuGetPackages.ps1` (all 9 NuGet packages + `net10.0` consumer smoke test passed).
  - `pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp typecheck` & `build:static` (`137/137` pages).
  - `pnpm --dir site build` (`14` pages including `/docs/mcp-apps/index.html`, `12` indexed).
  - Live Streamable HTTP MCP discovery against `08-McpAppsServer` + headless Edge CDP verification (`<iframe sandbox="allow-scripts">`, `ui/initialize` → `ui/notifications/tool-result` → `ui/notifications/size-changed` resize to `240px`, zero runtime errors).

---

## Open Decisions Before Starting

1. **Package name:** Confirm `Surfacekraft.McpApps` (matches `Surfacekraft.IntelligentUi` naming) vs. `Surfacekraft.A2ui.Hosting.McpApps`.
2. **SDK version bump:** Confirm upgrading `ModelContextProtocol` from `2.4.0` to `2.5.0` alongside `ModelContextProtocol.Extensions.Apps 2.5.0`.
3. **Default `tools/call` consent policy:** Auto-allow same-server tools marked `readOnlyHint: true` and require user confirmation for write/unknown tools (recommended), or require confirmation for all guest-initiated `tools/call` requests.
4. **Execution scope:** Ship Phases 1–2 first and pause to validate against `ModelContextProtocol.Extensions.Apps` real APIs before Phases 3–5 (same pattern used for `Surfacekraft.IntelligentUi`).

## Risks & Mitigations

| Risk | Mitigation |
| --- | --- |
| `ModelContextProtocol.Extensions.Apps` API surface or AOT warnings differ from docs | Inspect exact package XML docs/APIs in Phase 1.1 before implementing wrappers; verify `dotnet pack` + `IsAotCompatible` early |
| Large `ui://` HTML bundles bloating AG-UI SSE snapshots | Support lazy loading via `GET /api/mcp-apps/resource` with a configurable inline threshold (e.g., 64 KiB) |
| Guest iframe abusing `tools/call` or `ui/message` | Deny-by-default `McpAppBridgePolicy`, server-scoped routing, explicit confirmation for mutating/unknown tools, rate/size caps on `ui/update-model-context` |
| Shared sandbox extraction regressing Intelligent UI | Keep shared helpers minimal and re-run `ClientApp` `typecheck`, `build:static`, and live CDP smoke test after Phase 4.2 |
