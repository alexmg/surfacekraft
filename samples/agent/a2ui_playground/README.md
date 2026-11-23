# CopilotKit A2UI Playground (.NET Backend via MAF AG-UI)

This sample runs CopilotKit's unmodified [A2UI Playground](../../../CopilotKit/examples/showcases/a2ui-playground) frontend against a .NET backend powered by:

- **Microsoft Agent Framework AG-UI hosting** (`Microsoft.Agents.AI.Hosting.AGUI.AspNetCore`, `AddAGUIServer()` + `MapAGUIServer(...)`)
- **`A2UI.AgentSdk`** (`FileSystemCatalogProvider`, `CatalogConfig`, `A2uiGenerator`, `ExpressFormatFactory`, `DirectJsonFormatFactory`, and `ExpressDecompiler`)
- **`Yarp.ReverseProxy`** forwarding non-API browser traffic and Next.js HMR WebSockets to the unmodified Playground UI

## Architecture

```
Browser (http://localhost:5100)
   │
   ├── POST /api/copilotkit/agent/default/run       ──▶ MapAGUIServer (A2uiPlaygroundAgent + A2UI.AgentSdk)
   ├── GET  /api/copilotkit/info                    ──▶ Minimal API (CopilotKit Runtime v2 metadata)
   ├── POST /api/copilotkit/agent/{id}/connect      ──▶ Minimal API (idle SSE stream)
   ├── POST /api/copilotkit/agent/{id}/stop/{tid}   ──▶ Minimal API (cancels per-thread run CTS)
   ├── GET  /api/models                             ──▶ Minimal API (maps OPENAI_* to picker slot `gpt`)
   ├── POST /api/express                            ──▶ Minimal API (WithIdentifierIds + ExpressDecompiler)
   └── /{**catch-all}                               ──▶ YARP Reverse Proxy ──▶ Next.js (http://localhost:3100)
```

### How `A2UI.AgentSdk` Is Exercised

- **Catalog loading & pruning (`CatalogService`):** Loads `CopilotKit/examples/showcases/a2ui-playground/src/a2ui/export/inference-catalog.json` via `FileSystemCatalogProvider` and prunes the 3 server-only macros (`FlightCard`, `ProductCard`, `WeatherReport`), exposing the 121 browser-rendered components and 16 functions.
- **Dual inference formats (`A2uiPlaygroundAgent`):** Switches between `ExpressFormatFactory` (`express` mode) and `DirectJsonFormatFactory` (`json` mode) per request via `RunAgentInput.ForwardedProperties`.
- **Progressive streaming:** Feeds LLM token deltas into `processor.OpenStream(wrapped: true, afterRejectedBlock: "continue")`, emitting AG-UI `ACTIVITY_SNAPSHOT` / `ACTIVITY_DELTA` JSON patches with `Blueprint` placeholders for referenced-but-unwritten children and `CUSTOM` (`a2ui.pipeline`) events for the Playground's live Lines inspector and `format:stats` panel.
- **Retry & fallback:** On Express compile errors, re-parses the full reply with `processor.ParseResponse(...)` for exact diagnostics, retries once, and falls back to `DirectJsonFormatFactory` if Express fails a second time.
- **Decompilation (`POST /api/express`):** Renames non-identifier IDs using `A2uiCatalog.ComponentRefMap` and decompiles A2UI 1.0 operations back to Express via `ExpressDecompiler`.

## Prerequisites

1. .NET 8 SDK
2. Node.js >= 22 and `pnpm` (`pnpm@10`)
3. Initialized `CopilotKit` sparse submodule (from the repository root):
   ```powershell
   .\scripts\Update-CopilotKitSubmodule.ps1 -SkipRemoteUpdate
   ```
4. OpenAI-compatible model credentials:
   ```powershell
   $env:OPENAI_ENDPOINT = "https://api.openai.com/v1"
   $env:OPENAI_MODEL    = "gpt-4o"
   $env:OPENAI_API_KEY  = "<your-api-key>"
   ```

Optional environment variables:

| Variable | Default | Purpose |
| --- | --- | --- |
| `PLAYGROUND_FRONTEND_URL` | `http://localhost:3100` | Upstream URL for the unmodified Next.js Playground frontend |
| `PLAYGROUND_CATALOG_PATH` | Submodule `inference-catalog.json` | Override path to the A2UI 1.0 catalog JSON |

## Running the Playground

### Single-command launcher (recommended)

From the repository root:

```powershell
.\samples\agent\a2ui_playground\Start-Playground.ps1
```

Then open **http://localhost:5100** in your browser. The launcher installs frontend dependencies on first run if needed, starts the unmodified Next.js dev server on `:3100`, starts the .NET host on `:5100`, and stops both on `Ctrl+C`.

### Running in two terminals

Terminal 1 (unmodified Next.js frontend):

```powershell
cd CopilotKit\examples\showcases\a2ui-playground
pnpm install
pnpm exec next dev --port 3100
```

Terminal 2 (.NET backend + YARP proxy):

```powershell
dotnet run --project samples\agent\a2ui_playground\A2uiPlayground.Sample.csproj
```

Open **http://localhost:5100**.

## Observability

- **Structured console logging:** `CatalogService` passes `ILoggerFactory` into `CatalogConfig`, `A2uiGenerator`, and `ExpressDecompiler`. `appsettings.Development.json` sets `A2UI.AgentSdk` and `A2uiPlayground.Sample` to `Debug` (and `Yarp.ReverseProxy` / `Microsoft.AspNetCore` to `Warning`), so the console clearly shows catalog loading, processor creation (`express` vs `direct_json`), streaming parser open/close stats, compile retries/fallbacks, and `/api/express` decompilations.
- **OpenTelemetry tracing & metrics:** `A2UI.AgentSdk` emits built-in `System.Diagnostics.ActivitySource` spans and `System.Diagnostics.Metrics.Meter` instruments with zero extra dependencies. Subscribe via `.AddSource(A2uiDiagnostics.ActivitySourceName)` and `.AddMeter(A2uiDiagnostics.MeterName)` (both `"A2UI.AgentSdk"`).

## Automated Tests

```powershell
dotnet test tests/A2uiPlayground.Sample.Tests/A2uiPlayground.Sample.Tests.csproj
dotnet test tests/A2UI.AgentSdk.Tests/A2UI.AgentSdk.Tests.csproj --filter CopilotKitPlaygroundCatalogTests
```
