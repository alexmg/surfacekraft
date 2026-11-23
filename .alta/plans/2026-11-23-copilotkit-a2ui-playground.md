---
title: CopilotKit A2UI Playground with .NET Backend (MAF AG-UI)
status: done
created: 2026-11-23
summary: Integrate CopilotKit's A2UI Playground via a sparse-checkout git submodule and power it with a lean .NET backend using Microsoft Agent Framework's AG-UI hosting (MapAGUIServer) and A2UI.AgentSdk instead of porting the Node.js backend.
---

# CopilotKit A2UI Playground (.NET Backend via MAF AG-UI)

## 1. Architecture & Evaluation

Evaluated `D:\oss\CopilotKit\examples\showcases\a2ui-playground` (commit `544e64f042`) alongside Microsoft Agent Framework's AG-UI hosting (`Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` / `AGUI.Abstractions` / `AGUI.Server`) and `A2UI.AgentSdk`.

### 1.1 Why We Don't Need to Port the Node.js Backend

1. **Standard AG-UI Hosting (`MapAGUIServer`) replaces all custom SSE/protocol code:**
   - The Playground frontend (`<CopilotKitProvider runtimeUrl="/api/copilotkit">`) executes runs by posting a standard AG-UI `RunAgentInput` to `POST /api/copilotkit/agent/default/run` and consuming a standard AG-UI SSE stream (`RUN_STARTED`, `TEXT_MESSAGE_*`, `TOOL_CALL_*`, `ACTIVITY_SNAPSHOT`, `ACTIVITY_DELTA`, `CUSTOM`, `RUN_FINISHED`).
   - `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` (`AddAGUIServer()` + `MapAGUIServer(...)`, wrapping the official `AGUI.Abstractions` / `AGUI.Server` .NET SDK) natively handles `RunAgentInput` deserialization (including `ForwardedProps` via `chatOptions.TryGetRunAgentInput`), SSE framing, lifecycle events, cancellation, and pass-through of `ActivitySnapshotEvent`, `ActivityDeltaEvent`, and `CustomEvent` via `ChatResponseUpdate.RawRepresentation`.
   - Mounting `app.MapAGUIServer("/api/copilotkit/agent/default/run", playgroundAgent)` eliminates all hand-written AG-UI transport/SSE code. Only thin companion endpoints are needed for `GET /api/copilotkit/info`, `POST /api/copilotkit/agent/default/connect`, `POST /api/copilotkit/agent/default/stop/{threadId}`, `GET /api/models`, and `POST /api/express`.

2. **`A2UI.AgentSdk` replaces the Node.js Express/JSON composers, prompt builders, and decompiler:**
   - `A2UI.AgentSdk` already provides v1.0 catalog loading (`FileSystemCatalogProvider`, `CatalogConfig`, `A2uiGenerator`), **both** inference formats (`ExpressFormatFactory` and `DirectJsonFormatFactory` with streaming `OpenStream(afterRejectedBlock: "continue")` and `ParseResponse`), and `ExpressDecompiler`.
   - Using `inference-catalog.json` (trimmed of verbose style props) with the 3 server-only macro components (`FlightCard`, `ProductCard`, `WeatherReport`) excluded via a `CatalogTransformer` leaves the **121 browser-rendered components + 16 functions** that the React frontend renders directly.
   - This avoids porting ~4,400 LOC of Node.js playground-specific glue (11 hardcoded `show_*` templates, 5 external keyless API clients, geocoder, macro expander, custom JSON stream parser/repairer) while exercising **every core `A2UI.AgentSdk` v1.0 feature** directly against the real Playground UI.
   - Note: The Playground UI (`workbench.tsx` / `composer.tsx`) no longer exposes a Fixed/Templates mode picker to users — normal prompts always run in dynamic/auto mode. (Optional MAF `AIFunction` tools for live weather/places or macros can be added later without changing the architecture.)

3. **Zero-Modification `CopilotKit` Submodule via YARP Reverse Proxy:**
   - `examples/showcases/a2ui-playground` is completely self-contained (331 files, ~4.7 MB excluding `node_modules`/`.next`), ships its own `package.json`, `pnpm-lock.yaml`, and `pnpm-workspace.yaml`, and installs published `@copilotkit/*@1.85.0` packages from npm.
   - Adding `CopilotKit` as a git submodule with `--no-cone` sparse-checkout (`/examples/showcases/a2ui-playground/**`) mirrors `A2UI/` + `scripts/Update-A2uiSubmodule.ps1`.
   - Running the unmodified Next.js app on `:3100` behind the ASP.NET Core sample host on `:5100` (with `Yarp.ReverseProxy` forwarding non-API routes and Next.js HMR WebSockets) keeps the submodule 100% clean, avoids CORS/CSP issues, and preserves every frontend feature (Workbench, Express/JSON toggle, live Lines inspector, JSON editor + "Ask the model to change this", Design System switcher, `/components` docs, `/watch`, `/start`).

4. **Why NOT just point `/adk` at `MapAGUIServer`?**
   - CopilotKit's `/adk` route runs `CopilotRuntime` with `GenerativeUIMiddleware` enabled, which injects `render_ui` and performs all A2UI prompt generation and validation in Node.js — the backend agent has *no A2UI code*, so it would not test `A2UI.AgentSdk` at all (and `/adk` is a bare `<CopilotChat />` without the Playground workbench, Express/JSON toggle, or inspector).
   - Serving the main Playground (`/`) directly from `MapAGUIServer` + `A2UI.AgentSdk` tests `A2UI.AgentSdk` end-to-end as the real A2UI compiler, streaming parser, prompt generator, and decompiler.

### 1.2 Endpoint Map (Browser Origin `:5100`)

| Route | Handled by | Implementation |
| --- | --- | --- |
| `POST /api/copilotkit/agent/{agentId}/run` | **.NET (`MapAGUIServer`)** | MAF `AIAgent` + `A2UI.AgentSdk` (`ExpressFormat` & `DirectJsonFormat`) |
| `GET /api/copilotkit/info` | **.NET (minimal endpoint)** | Returns `{ version, agents: { default: { name } }, audioFileTranscriptionEnabled: false }` |
| `POST /api/copilotkit/agent/{agentId}/connect` | **.NET (minimal endpoint)** | Empty/idle SSE stream for initial client connect |
| `POST /api/copilotkit/agent/{agentId}/stop/{threadId}` | **.NET (minimal endpoint)** | Cancels active per-thread `CancellationTokenSource` |
| `GET /api/models` | **.NET (minimal endpoint)** | Reports configured OpenAI-compatible model (`OPENAI_ENDPOINT` / `OPENAI_MODEL` / `OPENAI_API_KEY`) mapped to frontend picker ID `gpt` |
| `POST /api/express` | **.NET (`A2UI.AgentSdk`)** | `withIdentifierIds` + `ExpressDecompiler` for JSON/Express tab |
| `/{**catch-all}` | **YARP → Next.js (`:3100`)** | Unmodified Playground UI, `/components`, `/watch`, `/catalog.json`, `/api/skills`, `/_next/**` |

### 1.3 Configuration & Caveats

- **Environment variables** (consistent with `samples/agent/restaurant_finder` and `samples/agent/travel_agent`):
  - `OPENAI_ENDPOINT`, `OPENAI_MODEL`, `OPENAI_API_KEY` (required)
  - Optional: `PLAYGROUND_FRONTEND_URL` (default `http://localhost:3100`), `PLAYGROUND_CATALOG_PATH` (defaults to submodule's `src/a2ui/export/inference-catalog.json`).
- **Package versions:** `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` (`1.28.0-preview.*`, referencing `AGUI.Abstractions` / `AGUI.Server` `1.0.1`) is scoped to the sample project; `src/A2UI.AgentSdk` remains dependency-free.
- **`.gitignore` note:** Root `.gitignore` ignores `[Ee]xpress/` (line 167) — do not name any directory `Express` inside the sample project.

---

## 2. Implementation Plan

### Phase 1: Submodule Setup & `A2UI.AgentSdk` Compatibility Spike

- [x] Add `CopilotKit` git submodule (`https://github.com/CopilotKit/CopilotKit.git`) at repo root `CopilotKit/`.
- [x] Create `scripts/Update-CopilotKitSubmodule.ps1` mirroring `scripts/Update-A2uiSubmodule.ps1`, applying `--no-cone` sparse-checkout pattern `/examples/showcases/a2ui-playground/**` with `-SubmodulePath` and `-SkipRemoteUpdate`.
- [x] Document the `CopilotKit` submodule workflow in root `README.md`.
- [x] Add SDK compatibility tests in `tests/A2UI.AgentSdk.Tests` loading `CopilotKit/examples/showcases/a2ui-playground/src/a2ui/export/inference-catalog.json` (excluding the 3 server-only macros) via `FileSystemCatalogProvider` → `CatalogConfig` → `A2uiGenerator`:
  - Verify `ExpressFormatFactory`: `PromptSnippet` generation, streaming `OpenStream(afterRejectedBlock: "continue")`, full `ParseResponse`, and error diagnostics on invalid Express.
  - Verify `DirectJsonFormatFactory`: `PromptSnippet` generation, streaming `OpenStream(afterRejectedBlock: "continue")`, and full `ParseResponse`.
  - Verify `ExpressDecompiler`: round-trip decompilation of representative Playground A2UI 1.0 operations.
- [x] Fix any `A2UI.AgentSdk` v1.0 / Express / DirectJson bugs uncovered against CopilotKit's 121-component catalog before building the sample.

### Phase 2: Sample Host, YARP Proxy, `MapAGUIServer` Wiring & Companion Endpoints

- [x] Create `samples/agent/a2ui_playground/A2uiPlayground.Sample.csproj` (`net8.0`, `Microsoft.NET.Sdk.Web`) referencing:
  - `src/A2UI.AgentSdk/A2UI.AgentSdk.csproj`
  - `Microsoft.Agents.AI`, `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` (prerelease), `Microsoft.Extensions.AI`, `Microsoft.Extensions.AI.OpenAI`, `OpenAI`
  - `Yarp.ReverseProxy`
- [x] Add `A2uiPlayground.Sample.csproj` to `a2ui-agent-dotnet.slnx` under `/samples/`.
- [x] Register `AddAGUIServer()`, `OpenAIClient` / `IChatClient`, and `Yarp.ReverseProxy` catch-all forwarding to `PLAYGROUND_FRONTEND_URL` (default `http://localhost:3100`, with WebSocket support for Next.js HMR).
- [x] Implement `CatalogService` loading the Playground A2UI 1.0 catalog from the submodule (pruning the 3 server-only macros via a `CatalogTransformer`) and exposing `A2uiGenerator` + `ExpressDecompiler`.
- [x] Implement the thin companion endpoints:
  - `GET /api/copilotkit/info`
  - `POST /api/copilotkit/agent/{agentId}/connect`
  - `POST /api/copilotkit/agent/{agentId}/stop/{threadId}` (tracking active run `CancellationTokenSource`s by `threadId`)
  - `GET /api/models` (reporting the configured OpenAI-compatible model as `gpt` with `available: true` so the Playground picker auto-selects it)
  - `POST /api/express` (`withIdentifierIds` renaming + `ExpressDecompiler`, returning `{ express, renamed }` or 400/413/422 errors).

### Phase 3: MAF `A2uiPlaygroundAgent` (`AIAgent` over `A2UI.AgentSdk`)

- [x] Implement `A2uiPlaygroundAgent` (extending `AIAgent` / `DelegatingAIAgent`) hosted via `app.MapAGUIServer("/api/copilotkit/agent/default/run", playgroundAgent)`:
  - Read `RunAgentInput` via `chatOptions.TryGetRunAgentInput(out RunAgentInput? input)` to extract `ForwardedProps` (`format`: `"express"` | `"json"`, plus `copilotkit.ui` action/surface metadata) and active thread cancellation token.
  - Detect update requests (surface action clicks or follow-up edits including `AskModel` hand-edited surfaces stored in tool/activity message history) to target an existing `surfaceId` or create a new `surfaceId`.
  - Select `ExpressFormatFactory(surfaceId: surfaceId)` or `DirectJsonFormatFactory(surfaceId: surfaceId)` via `A2uiGenerator.CreateProcessor(...)` and assemble the system prompt (`processor.PromptSnippet` + concise playground design rules from catalog `instructions`).
  - Stream tokens from `ChatClientAgent` / `IChatClient` into `processor.OpenStream(afterRejectedBlock: "continue")`:
    - Emit `ActivitySnapshotEvent` (`activityType: "generative-ui-surface"`, `status: "streaming"`) on surface creation and `ActivityDeltaEvent` (JSON Patch adding `operations/-`, progressive `Blueprint` placeholders for referenced-but-unwritten child IDs, and final `status: "ready"`).
    - Emit `CustomEvent` (`name: "a2ui.pipeline"`) for `run:start`, `compose:start`, `compose:first-token`, `compose:component` / `compose:line` (populating the Playground's live Lines pane), `paint`, `validate`, `format:stats` (with `ExpressDecompiler` size comparison), `done`, and `error`.
    - Emit conversational text outside `<a2ui>` / `<a2ui-json>` blocks as normal `TextContent` updates (automatically converted to `TEXT_MESSAGE_*` by `MapAGUIServer`).
  - On Express compile failure: re-parse full reply with `processor.ParseResponse(text)` for accurate diagnostics, retry once with the error fed back to the model, and optionally fall back to `DirectJsonFormatFactory` if the retry fails.

### Phase 4: Tests, Launcher & End-to-End Verification

- [x] Add automated unit/integration tests for the sample backend (using mocked `IChatClient` + `WebApplicationFactory`):
  - `POST /api/express` decompilation & `withIdentifierIds` renaming
  - `GET /api/models`, `GET /api/copilotkit/info`, `POST /api/copilotkit/agent/default/connect`, `POST /api/copilotkit/agent/default/stop/{threadId}`
  - `POST /api/copilotkit/agent/default/run` via `MapAGUIServer`: verify AG-UI SSE event stream (`RUN_STARTED`, `CUSTOM` `a2ui.pipeline`, `ACTIVITY_SNAPSHOT`, `ACTIVITY_DELTA`, `RUN_FINISHED`) for both Express and DirectJson modes, retry on invalid Express, and in-place surface updates.
- [x] Add `samples/agent/a2ui_playground/README.md` and `Start-Playground.ps1` launcher script (starts unmodified Next.js on `:3100` and .NET host on `:5100`).
- [x] Run `dotnet test` across the solution to confirm zero regressions.
- [x] Run live browser E2E verification against an OpenAI-compatible endpoint:
  - Express mode: prompt → progressive streaming → Lines inspector → `format:stats` → rendered surface across Design Systems (CopilotKit / shadcn / Material / BYOC).
  - JSON mode: toggle format picker to JSON → `DirectJsonFormat` streaming → Express decompilation in the JSON/Express tab.
  - Interactive flows: button/action click on a surface, JSON editor "Ask the model to change this", and Stop button.

---

## 3. Open Design Notes & Future Enhancements

- **Verify `MapAGUIServer` route & `RawRepresentation` behavior early in Phase 2:** Confirm exact `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` (`1.28.0-preview`) method signatures for `MapAGUIServer`, `TryGetRunAgentInput`, and `ActivitySnapshotEvent` / `ActivityDeltaEvent` / `CustomEvent` serialization on `ChatResponseUpdate.RawRepresentation` (and whether `MapAGUIServer` supports route parameters like `/api/copilotkit/agent/{agentId}/run` or fixed path `/api/copilotkit/agent/default/run`).
- **Optional later additions (out of initial scope):** If we later want live weather/places/routing/FX data or server-side macros (`FlightCard`, `ProductCard`, `WeatherReport`), they can be plugged in cleanly as standard Microsoft Agent Framework `AIFunction` tools without changing the AG-UI or `A2UI.AgentSdk` architecture.
