---
title: Tool-Calling Agent Mode with Switchable Roslyn CodeLens MCP Catalog & Solution Switching
status: completed
created: 2026-11-26
issue: https://github.com/alexmg/a2ui-dotnet/issues/13
summary: Pivot Issue #13 from mock sample data to a locally restored roslyn-codelens-mcp stdio integration behind a dedicated switchable roslyn-codelens/v1 catalog, complete with runtime .sln/.slnx solution switching, live A2UI OperationProgress streaming during solution loads and long tool calls, trust confirmation, custom code-analysis components and server macros, Run-tab tool telemetry, and backend tests.
---

# Roslyn CodeLens MCP Catalog & Tool-Calling Agent Mode

When this work is done, **A2UI.NET Playground** gains a second switchable A2UI catalog (**Roslyn CodeLens v1**) backed by real static Roslyn analysis via the `roslyn-codelens-mcp` .NET local tool over stdio (auto-restored on build via `.config/dotnet-tools.json` + MSBuild). Users can switch between the default **Playground v1.0** catalog and **Roslyn CodeLens v1**, inspect or load/switch/trust any local `.sln`/`.slnx` workspace at runtime (defaulting to `a2ui-agent-dotnet.slnx`) with live A2UI progress streaming, ask code-intelligence questions that trigger real `IChatClient` MCP tool calls (`get_project_health`, `get_complexity_metrics`, `find_uncovered_symbols`, `get_project_dependencies`, `get_source_generators`, `generate_test_skeleton`, etc.), and inspect every tool call and duration in the **Run** tab.

Beyond resolving [Issue #13](https://github.com/alexmg/a2ui-dotnet/issues/13) with real `.NET` tooling instead of synthetic flight/product mocks, this showcases multi-catalog `A2uiGenerator` capability negotiation, `IChatClient` + `FunctionInvokingChatClient` tool-calling composition with `A2uiChatClient`, reactive A2UI `updateDataModel` progress surfaces outside and inside chat, and domain-specific client components + server-side `MacroExpander` macros.

---

## Architecture & Data Flow

```mermaid
flowchart LR
  subgraph Browser["ClientApp (Next.js)"]
    UI["Composer &amp; Solution Switcher<br/>(renders live StaticSurface progress)"]
    CK["CopilotKitProvider<br/>key={catalogId}<br/>playgroundUI | codeLensUI"]
    RUN["BuildPanel &amp; AgentTap<br/>data:start / data:done / spans"]
    UI --> CK
    CK --> RUN
  end

  subgraph Server["A2UI.Playground (.NET 10)"]
    API["/api/catalog &amp; /api/csharp<br/>/api/codelens/solutions/* (SSE A2UI ops)"]
    CAT["CatalogService<br/>A2uiGenerator([playground, codeLens])<br/>Per-catalog MacroExpander &amp; Decompiler"]
    AG["A2uiPlaygroundAgent<br/>(A2uiAguiAgent)"]
    PIPE["A2uiChatClient<br/>&rarr; FunctionInvokingChatClient<br/>&rarr; OpenTelemetry &rarr; IChatClient"]
    MCP["RoslynCodeLensMcpService<br/>(IHostedService singleton)"]
    OBS["PlaygroundPipelineObserver<br/>&amp; PlaygroundSpanTracker"]

    AG --> PIPE
    AG --> OBS
    AG --> CAT
    PIPE --> MCP
    API --> MCP
    API --> CAT
  end

  subgraph Tool["Local Tool: dotnet tool run roslyn-codelens-mcp"]
    RCL["RoslynCodeLens.Mcp v2.20.0<br/>(.config/dotnet-tools.json + MSBuild restore)<br/>--tools &lt;read-only allowlist&gt;"]
    WS["MSBuild / Roslyn Workspaces<br/>(background load_solution + get_task_status)"]
    RCL --> WS
  end

  CK -- "POST /api/copilotkit/agent/default/run<br/>(forwardedProps: catalogId, format)" --> AG
  Browser -- "REST JSON / SSE A2UI ops" --> API
  MCP <-- "JSON-RPC stdio<br/>(ModelContextProtocol SDK)" --> RCL
```

---

## Key Design Decisions

| Decision | Choice | Rationale |
| --- | --- | --- |
| **Tool installation &amp; invocation** | Repo-local `.NET` tool manifest ([.config/dotnet-tools.json](.config/dotnet-tools.json)) + incremental MSBuild `RestoreCodeLensMcpTool` target | Eliminates manual `dotnet tool install -g` setup. MSBuild runs `dotnet tool restore` when `.config/dotnet-tools.json` changes (cached via stamp file so incremental builds skip it), and `RoslynCodeLensMcpService` invokes `dotnet tool run roslyn-codelens-mcp --allow-roll-forward -- ...` from the repo root. |
| **MCP host lifecycle** | Long-lived `IHostedService` singleton via `ModelContextProtocol` NuGet (`stdio`) | Live probing on `a2ui-agent-dotnet.slnx` showed cold heavy calls (`get_diagnostics`, `find_circular_dependencies`, `find_unused_symbols`) take **23–25s** and workspace loads take **~3s** (longer for larger solutions). Spawning per request is unusable; stdio avoids local port conflicts and auto-reconnects if the child exits. |
| **Runtime load &amp; tool progress** | Server-side `OperationProgress` macro expanded into `Progress` + `Timeline` primitives and driven via `A2uiSurfaceEmitter` (`createSurface` &rarr; `updateDataModel` &rarr; `closeSurface`) | Both solution switching (`load_solution(background: true)` + `get_task_status`) and heavy analysis calls can take seconds to tens of seconds. Because `RoslynCodeLens.Mcp` reports coarse task status (`Running`/`Succeeded`/`Failed` + `elapsedMs`) rather than per-project MCP progress notifications, the server pre-scans `.sln`/`.slnx` project count locally (0 ms) and streams honest staged + elapsed-time `updateDataModel` deltas into `StaticSurface` (solution modal) and optional pre-composition chat progress surfaces. |
| **Tool safety &amp; trust** | Pass read-only `--tools` allowlist to `roslyn-codelens-mcp`; manage trust via UI-confirmed REST API | `roslyn-codelens-mcp` includes mutating tools (`apply_code_action`, `rename_symbol`, `change_signature`, `revoke_trust`). Excluding them from the LLM toolset keeps the Playground strictly read-only. Dynamically loaded solutions require explicit user confirmation in UI before calling `trust_solution` (`get_diagnostics` with analyzers fails with `SolutionNotTrusted` otherwise). |
| **Middleware ordering** | `OpenAI` &rarr; `OpenTelemetry` &rarr; `FunctionInvokingChatClient` &rarr; `A2uiChatClient` &rarr; `A2uiAguiAgent` | `A2uiAguiAgent` rebuilds a single prompt via `AttemptMessagesTransformer` ([A2uiPlaygroundAgent.cs](samples/A2UI.Playground/A2uiPlaygroundAgent.cs)), which would erase `FunctionCallContent` / `FunctionResultContent` if `FunctionInvokingChatClient` sat outside `A2uiChatClient`. Placed **inside** `A2uiChatClient`, tool loops finish inside one `StreamSingleAttemptAsync` pass, `options.Clone()` preserves `Tools`, retries/DirectJson fallback apply cleanly to the final `<a2ui>` block, and `FunctionCallContent`/`FunctionResultContent` updates stream through [A2uiChatClient.cs](src/A2UI.Extensions.AI/A2uiChatClient.cs#L470-L480). |
| **Shared library vs. sample** | General multi-catalog, tool-forwarding, and progress-hook primitives in `A2UI.Hosting.AGUI`; MCP &amp; CodeLens logic in `samples/A2UI.Playground` | `A2uiAguiAgent` currently hardcodes a single `_options.Catalog`, omits `ChatOptions.Tools` propagation, and ignores `FunctionCallContent`/`FunctionResultContent` in its switch loop ([A2uiAguiAgent.cs](src/A2UI.Hosting.AGUI/A2uiAguiAgent.cs#L235-L366)). Adding optional `CatalogResolver`, `ConfigureChatOptions`, and `IA2uiAguiRunObserver.OnToolCall`/`OnToolResult` keeps `src/` clean and reusable. |
| **Catalog switching** | Separate `roslyn-codelens/v1` catalog alongside `playground/v1`, registered together on `A2uiGenerator` | Demonstrates real `CatalogResolver` negotiation (`supportedCatalogIds` / `forwardedProps.catalogId`). CodeLens prunes consumer cards (`FlightCard`, `ProductCard`, `WeatherReport`, `RecipeCard`, `RouteMap`, maps) and adds dev-focused components (`SymbolCard`, `DependencyGraph`, `DiagnosticList`, `HierarchyTree`, `ApiDiffList`) + server macros (`ProjectHealthCard`, `ComplexityHotspot`, `DiBindingCard`, `TestGapActionCard`, `OperationProgress`, `McpErrorNotice`). |
| **Provider switching in React** | Key `CopilotKitProvider` on `catalogId` | `@copilotkit/react-core` ties `generativeUI` surface validation to the active `createGenerativeUI` instance; keying on `catalogId` guarantees `codeLensUI` and `playgroundUI` render and validate cleanly without mixing incompatible surface catalogs in one thread. |

---

## Shared Library Enhancements (`src/A2UI.Hosting.AGUI`)

Keep all MCP and Playground-specific concerns in `samples/A2UI.Playground`, while closing three genuine gaps in `A2UI.Hosting.AGUI`:

1. **Per-run catalog selection ([A2uiAguiAgent.cs](src/A2UI.Hosting.AGUI/A2uiAguiAgent.cs#L19-L99)):**
   - Add `Func<RunAgentInput?, A2uiCatalog?>? CatalogResolver` and `Func<RunAgentInput?, JsonNode?>? RendererCapabilitiesResolver` to `A2uiAguiAgentOptions`.
   - Use the resolved `activeCatalog` for `runContext.CatalogId`, `A2uiProgressiveSurfaceSession`, and `req.RendererCapabilities` in `ChatOptions.WithA2ui(...)`.
2. **Per-run `ChatOptions` / `Tools` configuration ([A2uiAguiAgent.cs](src/A2UI.Hosting.AGUI/A2uiAguiAgent.cs#L242-L258)):**
   - Add `Action<A2uiAguiRunContext, ChatOptions>? ConfigureChatOptions` so hosts can attach catalog-scoped `AIFunction` tools per request without mutating global `IChatClient` state.
3. **Tool-call telemetry callbacks ([IA2uiAguiRunObserver.cs](src/A2UI.Hosting.AGUI/IA2uiAguiRunObserver.cs#L29-L57)):**
   - Add default-implemented methods:
     ```csharp
     IEnumerable<AgentResponseUpdate> OnToolCall(A2uiAguiRunContext context, FunctionCallContent call) => [];
     IEnumerable<AgentResponseUpdate> OnToolResult(A2uiAguiRunContext context, FunctionResultContent result) => [];
     ```
   - Dispatch `case FunctionCallContent` and `case FunctionResultContent` inside `A2uiAguiAgent.RunCoreStreamingAsync`. Note: when a run emits pre-composition progress frames via `CreateSurface`, the subsequent first `livePaint` / final `CreateSurface(..., Replace = true)` uses the same `MessageId` so the progress card is cleanly replaced in-place by the final answer.

---

## Playground Backend (`samples/A2UI.Playground`)

### 1. Local Tool Manifest, MSBuild Restore, &amp; `RoslynCodeLensMcpService`
- Create `.config/dotnet-tools.json` pinning `RoslynCodeLens.Mcp` (`2.20.0`) with command `roslyn-codelens-mcp`.
- Add `RestoreCodeLensMcpTool` MSBuild target in [A2UI.Playground.csproj](samples/A2UI.Playground/A2UI.Playground.csproj) (`BeforeTargets="Build"`, `Condition="'$(RestoreCodeLensTool)' != 'false' And Exists('$(MSBuildThisFileDirectory)..\..\.config\dotnet-tools.json')"`) using `Inputs`/`Outputs` stamp file (`$(IntermediateOutputPath)roslyn-codelens-tool.stamp`) to run `dotnet tool restore` automatically once per manifest change.
- Add NuGet package `ModelContextProtocol` (`2.4.0`) to [A2UI.Playground.csproj](samples/A2UI.Playground/A2UI.Playground.csproj).
- Extend [PlaygroundOptions.cs](samples/A2UI.Playground/PlaygroundOptions.cs) with `CodeLensOptions` (optional overrides: `CODELENS_ENABLED` defaulting to `true`, `CODELENS_MCP_COMMAND`, `CODELENS_SOLUTION_PATH` auto-discovering `a2ui-agent-dotnet.slnx`).
- Implement `RoslynCodeLensMcpService : IHostedService, IAsyncDisposable`:
  - Resolves repo root containing `.config/dotnet-tools.json` and launches `dotnet tool run roslyn-codelens-mcp --allow-roll-forward -- --tools <readOnlyCsv> <defaultSlnx>` (falling back to `CODELENS_MCP_COMMAND` if set), with `ActivitySource("A2UI.Playground.Mcp")` spans and lazy auto-reconnect.
  - Exposes `IReadOnlyList<AIFunction> AnalysisTools` (read-only analysis tools only; solution-mutating tools stay on the REST API) and typed solution/task helpers (`ListSolutionsAsync`, `StartLoadSolutionAsync` using `load_solution(background: true)`, `GetTaskStatusAsync`, `SetActiveSolutionAsync`, `UnloadSolutionAsync`, `TrustSolutionAsync`, `ListTrustedPathsAsync`).
  - Defensive runtime fallback: if disabled (`CODELENS_ENABLED=false`) or process startup fails unexpectedly, surfaces `Status = Unavailable` cleanly rather than crashing Playground startup.

### 2. Live A2UI Progress &amp; Solution Management Endpoints (`Program.cs`)
- **Why &amp; how A2UI drives progress cleanly:**
  - `RoslynCodeLens.Mcp` does **not** emit per-project MCP `notifications/progress` events; `load_solution(background: true)` returns a `taskId` and `get_task_status` returns `status` (`Running`/`Succeeded`/`Failed`) and `elapsedMs`.
  - To showcase A2UI's reactive `dataModel` binding without inventing a one-off loading widget, the `.NET` backend builds a standard A2UI 1.0 surface using the `OperationProgress` macro (expanded via `MacroExpander` into `Card`, `Progress`, `Timeline`, `Badge`, `KeyValueList` bound to `@path: "/progress/*"`) and streams `A2uiSurfaceEmitter` operations over SSE!
  - Before calling `load_solution(background: true)`, a lightweight `.sln`/`.slnx` parser inspects the manifest (0 ms) to extract project count and names for the initial `createSurface` + `Timeline` steps; as `get_task_status(taskId, waitSeconds: 1)` ticks, the backend emits `updateDataModel` patches (`percent` using staged + asymptotic elapsed progression capped at `92%` until completion, `elapsed`, `phase`, step statuses) and concludes with `100%` + loaded/skipped summary + `closeSurface` (`status: "ready"`).
- **Endpoints:**
  - `GET /api/codelens/solutions` &rarr; MCP status, active solution, loaded solutions (`list_solutions`), and trusted paths (`list_trusted_paths`).
  - `POST /api/codelens/solutions/load` (`{ path, include?, rootProjects? }`) &rarr; validates existing `.sln`/`.slnx` path and streams `text/event-stream` A2UI 1.0 operations (`createSurface` &rarr; `updateDataModel` &rarr; `closeSurface` + final solution state event), powering a live `StaticSurface` inside the Solution Switcher!
  - `POST /api/codelens/solutions/active` (`{ nameOrPath }`) &rarr; calls `set_active_solution`.
  - `POST /api/codelens/solutions/unload` (`{ nameOrPath }`) &rarr; calls `unload_solution`.
  - `POST /api/codelens/solutions/trust` (`{ path, scope? }`) &rarr; **only invoked after explicit UI confirmation modal**; calls `trust_solution` (`scope: "session"` default).

### 3. Multi-Catalog `CatalogService`, `CodeLensMacros`, &amp; Agent Wiring
- Create `CodeLensMacros.cs` alongside [PlaygroundMacros.cs](samples/A2UI.Playground/PlaygroundMacros.cs) defining 6 A2UI 1.0 server macros for `roslyn-codelens/v1`:
  - `OperationProgress` (reusable progress card: title, subtitle, status `Badge`, linear `Progress` bound to `@path`, phase `Timeline`, and `KeyValueList` metrics — used both by `/api/codelens/solutions/load` and optionally during slow chat tool execution!)
  - `ProjectHealthCard` (wraps `get_project_health` 7-dimension counts + severity badge)
  - `ComplexityHotspot` (symbol signature, cyclomatic &amp; cognitive complexity bars, nesting depth, `file:line`)
  - `DiBindingCard` (service type &rarr; implementation, lifetime badge, registration site)
  - `TestGapActionCard` (uncovered high-complexity hotspot + `Button` triggering `generate_test_skeleton`)
  - `McpErrorNotice` (actionable callout for `NoSolutionLoaded`, `SolutionNotTrusted`, `SymbolNotFound`)
- Update [CatalogService.cs](samples/A2UI.Playground/CatalogService.cs) to load **both** `inference-catalog.json` (`playground/v1`) and `codelens-inference-catalog.json` (`roslyn-codelens/v1`), expose per-catalog profiles (`Catalog`, `TransportCatalog`, `MacroExpander`, `DecompilerService`), build a **combined** `A2uiGenerator([playgroundConfig, codeLensConfig])`, and expose a helper to build/expand the `OperationProgress` A2UI surface for `/api/codelens/solutions/load`.
- Update `GET /api/catalog`, `POST /api/csharp`, and `MapA2uiExpressEndpoint` so each inspects `catalogId` (query param or `ops` `createSurface.catalogId`) and formats/decompiles against the matching catalog.
- Wire `.UseFunctionInvocation()` **before** `.UseA2ui(...)` (inner to `A2uiChatClient`) and update [A2uiPlaygroundAgent.cs](samples/A2UI.Playground/A2uiPlaygroundAgent.cs) to select catalog via `forwardedProps.catalogId`, attach `RoslynCodeLensMcpService.AnalysisTools` when CodeLens is active, use a CodeLens-tailored system prompt, and (optionally in `PlaygroundPipelineObserver` / `OnToolCall`) stream an in-place `OperationProgress` surface while long MCP analysis tools (`get_diagnostics`, `find_unused_symbols`, etc.) execute before replacing it with the final A2UI surface (`Replace = true`).
- Update [PlaygroundPipelineObserver.cs](samples/A2UI.Playground/PlaygroundPipelineObserver.cs) &amp; [PlaygroundSpanTracker.cs](samples/A2UI.Playground/PlaygroundSpanTracker.cs) to emit `data:start` / `data:done` tool events (`{ tool, callId, durationMs, ok }`) and record `A2UI.Playground.Mcp` spans.

---

## Playground Frontend (`samples/A2UI.Playground/ClientApp`)

1. **New `roslyn-codelens/v1` Catalog (`src/a2ui/codelens/`):**
   - `ids.ts`: `CODELENS_CATALOG_ID = "https://a2ui-dotnet.dev/a2ui/catalogs/roslyn-codelens/v1"`.
   - `definitions.ts`: Compose shared primitives from `catalog/definitions` (`layout`, `content`, `data` including `Progress` &amp; `Timeline`, `charts`, `inputs`, `feedback`), omit consumer/geo modules (`FlightCard`, `ProductCard`, `WeatherReport`, `RecipeCard`, `RouteMap`, `Map`, `CircleMap`, `ChoroplethMap`), and add 5 custom CodeLens components:
     - `SymbolCard` (FQN, kind badge, project, file:line, summary/signature, modifiers, quick action button)
     - `DependencyGraph` (layered project dependency list/graph with direct &amp; transitive edges from `get_project_dependencies`)
     - `DiagnosticList` (filterable compiler/analyzer diagnostics with severity pills, rule IDs like `CS0168`/`CA1822`, file:line)
     - `HierarchyTree` (expandable base types, interfaces, derived types/implementations from `get_type_hierarchy`)
     - `ApiDiffList` (public API members &amp; breaking-change indicators from `get_public_api_surface` / `find_breaking_changes`)
   - `renderers.tsx` &amp; `catalog.ts`: Reuse standard `markedStandard` + shared renderers + new CodeLens renderers, wrapped in `a2-node`. Export `codeLensUI`.
   - `macros.ts`: Mirror `CodeLensMacros` metadata (including `OperationProgress`) for `export-catalog.ts`.
   - Update [export-catalog.ts](samples/A2UI.Playground/ClientApp/scripts/export-catalog.ts) to also generate `src/a2ui/export/codelens-catalog.json` and `src/a2ui/export/codelens-inference-catalog.json`.

2. **`StaticSurface` &amp; Catalog / Solution Switcher UI:**
   - Update [static-surface.tsx](samples/A2UI.Playground/ClientApp/src/components/app/static-surface.tsx) (`StaticGenUIProvider` + `StaticSurface`) to accept optional `catalogId` and `status?: "streaming" | "ready"` props so any A2UI surface rendered outside chat (including the live SSE `OperationProgress` surface during solution loading) reuses CopilotKit's live patch/data-model binding engine seamlessly.
   - Extend [providers.tsx](samples/A2UI.Playground/ClientApp/src/components/app/providers.tsx) (`ModeContext` + `a2ui-run-settings`) with `catalogId` (`"playground"` | `"roslyn-codelens"`), switching `generativeUI.ui` (`playgroundUI` vs `codeLensUI`), forwarding `catalogId`, and keying `<CopilotKitProvider key={catalogId} ...>`.
   - Add a **Catalog** picker (in [composer.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/composer.tsx)) and, when **Roslyn CodeLens** is active, a **Solution pill &amp; popover** displaying:
     - Active solution + loaded solutions list (**Switch** / **Unload**),
     - **Load `.sln`/`.slnx`** input submitting to `POST /api/codelens/solutions/load` and rendering the streamed A2UI `OperationProgress` surface inline via `<StaticSurface ops={loadOps} catalogId={CODELENS_CATALOG_ID} status={loadStatus} />`!
     - Explicit **Trust analyzers** confirmation dialog for untrusted solutions.
   - Update [catalog-drawer.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/catalog-drawer.tsx) so its default selected preset tracks `catalogId` and surfaces MCP tool readiness.

3. **Example Prompts, Run Inspector, &amp; `/components` Docs:**
   - Add `"Roslyn CodeLens (.NET)"` prompts in `src/lib/example-prompts.ts` (prioritizing/filtering starters by active `catalogId`).
   - Enhance [agent-tap.tsx](samples/A2UI.Playground/ClientApp/src/components/app/agent-tap.tsx), `src/lib/run-store.ts`, and [build-panel.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/build-panel.tsx) to show `data:start` / `data:done` tool calls and durations clearly in the Run timeline and spans card.
   - Document the 5 CodeLens components and 6 macros (including `OperationProgress`) on `/components`.

---

## Implementation Steps

### Phase 1: Shared Library Hooks (`src/A2UI.Hosting.AGUI`)
- [x] Extend `A2uiAguiAgentOptions` in [A2uiAguiAgent.cs](src/A2UI.Hosting.AGUI/A2uiAguiAgent.cs) with `CatalogResolver`, `RendererCapabilitiesResolver`, and `ConfigureChatOptions`.
- [x] Update `A2uiAguiAgent.RunCoreStreamingAsync` to apply resolved catalog/options per run and invoke `IA2uiAguiRunObserver.OnToolCall` / `OnToolResult` for `FunctionCallContent` / `FunctionResultContent`.
- [x] Add `OnToolCall` / `OnToolResult` default methods to [IA2uiAguiRunObserver.cs](src/A2UI.Hosting.AGUI/IA2uiAguiRunObserver.cs).
- [x] Add unit tests in `tests/A2UI.Hosting.AGUI.Tests` verifying per-run `CatalogResolver`, `Tools` propagation to `A2uiChatClient`, and `OnToolCall`/`OnToolResult` emission order.

### Phase 2: Local Tooling, MCP Integration &amp; Multi-Catalog Backend (`samples/A2UI.Playground`)
- [x] Create `.config/dotnet-tools.json` pinning `RoslynCodeLens.Mcp` (`2.20.0`) and add incremental `RestoreCodeLensMcpTool` MSBuild target + `ModelContextProtocol` (`2.4.0`) package reference to [A2UI.Playground.csproj](samples/A2UI.Playground/A2UI.Playground.csproj).
- [x] Extend [PlaygroundOptions.cs](samples/A2UI.Playground/PlaygroundOptions.cs) with `CodeLensOptions` and implement `RoslynCodeLensMcpService.cs` (`IHostedService`, local tool runner via `dotnet tool run roslyn-codelens-mcp`, read-only `--tools` allowlist, `A2UI.Playground.Mcp` `ActivitySource`, auto-discover default `.slnx`, `.sln`/`.slnx` lightweight pre-scanner, and solution/task/trust helpers).
- [x] Implement `CodeLensMacros.cs` (`OperationProgress`, `ProjectHealthCard`, `ComplexityHotspot`, `DiBindingCard`, `TestGapActionCard`, `McpErrorNotice`) and update [CatalogService.cs](samples/A2UI.Playground/CatalogService.cs) to host both catalogs in one `A2uiGenerator` with per-catalog `MacroExpander` + `DecompilerService`.
- [x] Wire `.UseFunctionInvocation()` inside `.UseA2ui(...)` in [Program.cs](samples/A2UI.Playground/Program.cs) / [A2uiPlaygroundAgent.cs](samples/A2UI.Playground/A2uiPlaygroundAgent.cs), add CodeLens system prompt &amp; pre-composition tool progress surface emission, and register `/api/codelens/solutions*` endpoints (with `POST /api/codelens/solutions/load` streaming live A2UI `OperationProgress` frames via SSE).
- [x] Update `/api/catalog`, `/api/csharp`, and `MapA2uiExpressEndpoint` for catalog-aware formatting, and update [PlaygroundPipelineObserver.cs](samples/A2UI.Playground/PlaygroundPipelineObserver.cs) &amp; [PlaygroundSpanTracker.cs](samples/A2UI.Playground/PlaygroundSpanTracker.cs) for `data:start`/`data:done` tool timings &amp; CodeLens macro stats.

### Phase 3: Frontend `roslyn-codelens/v1` Catalog, Switchers &amp; Progress Surface (`samples/A2UI.Playground/ClientApp`)
- [x] Create `src/a2ui/codelens/` (`ids.ts`, `definitions.ts`, `renderers.tsx`, `macros.ts`, `catalog.ts`, `instructions.ts`) and extend [export-catalog.ts](samples/A2UI.Playground/ClientApp/scripts/export-catalog.ts) to emit `codelens-catalog.json` and `codelens-inference-catalog.json`; run `pnpm catalog:export`.
- [x] Generalize [static-surface.tsx](samples/A2UI.Playground/ClientApp/src/components/app/static-surface.tsx) (`catalogId`, `status`) and update [providers.tsx](samples/A2UI.Playground/ClientApp/src/components/app/providers.tsx) with switchable `catalogId`, dynamic `generativeUI`, and `CopilotKitProvider` keying.
- [x] Add Catalog switcher + Solution switcher popover (load/switch/unload, inline streamed A2UI `OperationProgress` `<StaticSurface>`, and explicit trust confirmation modal) to [composer.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/composer.tsx) and update [catalog-drawer.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/catalog-drawer.tsx).
- [x] Add `"Roslyn CodeLens (.NET)"` prompts in `src/lib/example-prompts.ts`, enhance Run-tab tool-call timeline rendering in [build-panel.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/build-panel.tsx), and document CodeLens components &amp; macros on `/components`.

### Phase 4: Tests &amp; Documentation
- [x] Add backend unit &amp; integration tests in `tests/A2uiPlayground.Sample.Tests` covering: multi-catalog `/api/catalog` + `A2uiGenerator` switching, `FunctionInvokingChatClient` tool-call &rarr; A2UI round-trip via `FakeStreamingChatClient`, `a2ui.pipeline` `data:start`/`data:done` tool events, C# formatter on CodeLens surfaces, and `/api/codelens/solutions*` (including streamed A2UI `OperationProgress` events on `/load`, mocking `IRoslynCodeLensService` + optional gated live smoke test).
- [x] Update [samples/A2UI.Playground/README.md](samples/A2UI.Playground/README.md) and root [README.md](README.md) to document the switchable Roslyn CodeLens catalog, automatic local tool restore (`.config/dotnet-tools.json`), runtime solution switching &amp; trust model, and example prompts.

---

## Verification Plan

1. **Local tool restore &amp; full .NET build/test:**
   ```powershell
   dotnet test a2ui-agent-dotnet.slnx
   ```
   Expect: MSBuild automatically runs `dotnet tool restore` from `.config/dotnet-tools.json` on clean build (and skips on incremental builds); `dotnet tool run roslyn-codelens-mcp` works without any global install; all existing and new `A2UI.Hosting.AGUI.Tests` + `A2uiPlayground.Sample.Tests` pass.
2. **Frontend export, types &amp; static bundle:**
   ```powershell
   pnpm --dir samples/A2UI.Playground/ClientApp catalog:export
   pnpm --dir samples/A2UI.Playground/ClientApp typecheck
   pnpm --dir samples/A2UI.Playground/ClientApp build:static
   ```
   Expect: `codelens-catalog.json` and `codelens-inference-catalog.json` generated cleanly; 0 TypeScript errors; static build succeeds.
3. **End-to-end live verification (when `OPENAI_*` configured):**
   - Start Playground (`dotnet run --project samples/A2UI.Playground` or AppHost).
   - Switch to **Roslyn CodeLens v1**, confirm default active solution shows `a2ui-agent-dotnet.slnx` (14 projects).
   - Run `"Give me a health dashboard of this solution"` &rarr; verify pre-composition `OperationProgress` card updates live (or tool calls appear in **Run** tab) and renders `ProjectHealthCard` macros + charts.
   - Load another `.sln`/`.slnx` via Solution switcher &rarr; confirm inline streamed A2UI `OperationProgress` `StaticSurface` animates phases/elapsed time to 100%, shows untrusted indicator until confirmed, and switches active solution cleanly.

---

<details>
<summary>Appendix: Verified roslyn-codelens-mcp Tool Allowlist, Parameter Nuances &amp; Prompt Starters</summary>

### Read-Only MCP Tool Allowlist (`--tools`)
Verified against installed `RoslynCodeLens.Mcp v2.20.0` (`D:\alexmg\a2ui-dotnet\a2ui-agent-dotnet.slnx` loaded cleanly with 14 projects):
- **Overview &amp; health:** `get_project_health`, `get_complexity_metrics`, `find_large_classes`, `find_god_objects`, `find_unused_symbols`, `find_naming_violations`, `get_diagnostics`
- **Architecture &amp; dependencies:** `get_project_dependencies` (requires `project`), `find_circular_dependencies`, `get_nuget_dependencies`, `check_architecture`, `get_source_generators`, `get_di_registrations` (requires `symbol`), `get_public_api_surface`, `find_breaking_changes`
- **Symbols &amp; flow:** `search_symbols`, `get_symbol_context`, `get_type_hierarchy`, `get_type_overview`, `get_file_overview`, `find_implementations`, `find_references`, `find_callers`, `get_call_graph`, `get_method_source`, `find_async_violations`, `find_disposable_misuse`, `find_reflection_usage`, `find_obsolete_usage`
- **Testing &amp; gaps:** `find_uncovered_symbols`, `get_test_summary`, `find_tests_for_symbol`, `generate_test_skeleton` (non-mutating; returns C# text + TodoNotes)
- **Read-only metadata (REST-backed solution switching uses `list_solutions`, `load_solution`, `set_active_solution`, `unload_solution`, `trust_solution`, `list_trusted_paths`, `get_task_status` outside LLM tools):** `list_solutions`, `list_trusted_paths`

> **Excluded mutating / risky tools:** `apply_code_action`, `rename_symbol`, `change_signature`, `trust_solution`, `revoke_trust`, `rebuild_solution` are excluded from LLM `--tools` so prompts cannot edit source files or auto-trust arbitrary workspaces.

### Key Schema &amp; Latency Nuances Observed Live
- `get_project_health` (`project?`, `hotspotsPerDimension=5`) &mdash; single call returns 7 dimensions per project (`complexityHotspots`, `largeClasses`, `namingViolations`, `unusedSymbols`, `reflectionUsages`, `asyncViolations`, `disposableMisuse`).
- `get_project_dependencies` requires `project` (single project name or `.csproj`), so prompts comparing the whole solution loop per project or summarize a target project.
- `get_di_registrations` requires `symbol` (simple or FQN type name), not an empty solution-wide scan.
- `find_uncovered_symbols` (`{}`) returns `{ totalSymbols, coveredCount, uncoveredCount, coveragePercent, riskHotspotCount, items }` (on `a2ui-agent-dotnet.slnx`: 1629 total, 26% reference-covered, 127 risk hotspots with complexity >= 5).
- Cold heavy scans (`get_diagnostics`, `find_circular_dependencies`, `find_unused_symbols`) run ~23–25s, while `load_solution(background: true)` + `get_task_status` returns `status` + `elapsedMs` without per-project MCP progress notifications.

### Starter Prompts for `"Roslyn CodeLens (.NET)"`
1. `"Give me a health dashboard of this solution across all projects"` (`get_project_health` &rarr; `ProjectHealthCard` grid + complexity chart)
2. `"Find the top 10 most complex methods and rank refactoring priorities"` (`get_complexity_metrics` &rarr; `ComplexityHotspot` list)
3. `"Show project dependency graph and check for circular dependencies"` (`get_project_dependencies` + `find_circular_dependencies` &rarr; `DependencyGraph`)
4. `"Which public methods with complexity >= 5 have no test coverage? Suggest test skeletons for the top one"` (`find_uncovered_symbols` + `generate_test_skeleton` &rarr; `TestGapActionCard` + `CodeBlock`)
5. `"Inspect source generators and DI registrations for A2UI services"` (`get_source_generators` + `get_di_registrations` &rarr; `DiBindingCard`)
6. `"Check for async violations, disposable misuse, and compiler diagnostics"` (`find_async_violations` + `find_disposable_misuse` + `get_diagnostics` &rarr; `DiagnosticList`)

</details>
