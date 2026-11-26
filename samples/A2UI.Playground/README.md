# A2UI.NET Playground (.NET Backend via MAF AG-UI)

This sample runs the [A2UI.NET Playground](ClientApp) frontend against a .NET backend powered by:

- **`A2UI.Extensions.AI`** (`A2uiChatClient` / `ChatClientBuilderExtensions.UseA2ui(...)` delegating `IChatClient` middleware for prompt snippet injection, streaming parsing, macro expansion, compile retries, Express-to-DirectJson fallback, and OpenTelemetry diagnostics)
- **`A2UI.Hosting.AGUI`** (generic AG-UI hosting: `A2uiAguiAgent` with per-run `CatalogResolver` & `ConfigureChatOptions`, `A2uiSurfaceEmitter`, `A2uiPendingChildFrameBuilder`, `A2uiProgressiveSurfaceSession`, `AguiActivityMessageMiddleware`, `ActiveRunRegistry`, `IA2uiAguiRunObserver`, and `MapA2uiExpressEndpoint`)
- **`A2UI.Hosting.CopilotKit`** (CopilotKit Runtime v2 & Generative UI v2 integration: `UseCopilotKit(...)`, `CopilotKitSurfaceEnvelope`, `CopilotKitConversationHelper`, and `MapCopilotKitRuntimeEndpoints`)
- **`A2UI.AgentSdk`** (`FileSystemCatalogProvider`, `CatalogConfig`, multi-catalog `A2uiGenerator`, `ExpressFormatFactory`, `DirectJsonFormatFactory`, `MacroExpander`, and `ExpressDecompiler`)
- **`RoslynCodeLens.Mcp`** (repo-local `.NET` tool pinned in [`.config/dotnet-tools.json`](../../.config/dotnet-tools.json), automatically restored on build and wired over stdio via `ModelContextProtocol` when the **Roslyn CodeLens v1** catalog is active)
- **`Yarp.ReverseProxy` or Static Export** forwarding non-API browser traffic and Next.js HMR WebSockets in dev mode, or serving the pre-built Next.js static export (`samples/A2UI.Playground/ClientApp/out` / `wwwroot`) in non-dev/Release mode

## Architecture

```
Browser (http://localhost:5100)
   │
   ├── POST /api/copilotkit/agent/default/run       ──▶ MapAGUIServer (A2uiPlaygroundAgent : A2uiAguiAgent)
   ├── GET  /api/copilotkit/info                    ──▶ MapCopilotKitRuntimeEndpoints (CopilotKit Runtime v2 metadata)
   ├── POST /api/copilotkit/agent/{id}/connect      ──▶ MapCopilotKitRuntimeEndpoints (idle SSE stream)
   ├── POST /api/copilotkit/agent/{id}/stop/{tid}   ──▶ MapCopilotKitRuntimeEndpoints (ActiveRunRegistry cancellation)
   ├── GET  /api/models                             ──▶ Minimal API (real configured OPENAI_MODEL availability)
   ├── GET  /api/catalog                            ──▶ Minimal API (Playground + CodeLens + Basic catalogs & PromptSnippets)
   ├── GET  /api/codelens/solutions                 ──▶ Minimal API (MCP workspace status, loaded & trusted solutions)
   ├── POST /api/codelens/solutions/load            ──▶ Minimal API (SSE A2UI OperationProgress + load_solution)
   ├── POST /api/codelens/solutions/{active,unload,trust} ──▶ Minimal API (switch, unload, explicit UI trust confirmation)
   ├── POST /api/csharp                             ──▶ Minimal API (A2UI 1.0 JSON -> PlaygroundCatalog / CodeLensCatalog C#)
   ├── POST /api/express                            ──▶ MapA2uiExpressEndpoint (catalog-aware ExpressDecompiler)
   └── /{**catch-all}                               ──▶ Static export (Release/static) or YARP Reverse Proxy ──▶ Next.js (:3100)
```

### How the Libraries Are Exercised

- **Multi-catalog loading & server-side macros (`CatalogService`, `PlaygroundMacros`, `CodeLensMacros`):** Loads both `inference-catalog.json` (`playground/v1`, 121 primitives + `FlightCard`/`ProductCard` macros) and `codelens-inference-catalog.json` (`roslyn-codelens/v1`, 116 primitives including `SymbolCard`, `DependencyGraph`, `DiagnosticList`, `HierarchyTree`, `ApiDiffList` + 6 CodeLens macros including `OperationProgress`, `ProjectHealthCard`, `ComplexityHotspot`, `DiBindingCard`, `TestGapActionCard`, `McpErrorNotice`) onto a single `A2uiGenerator`. Per-run negotiation uses `A2uiAguiAgentOptions.CatalogResolver`, `RendererCapabilitiesResolver`, and `ConfigureChatOptions`.
- **Switchable Roslyn CodeLens MCP mode & Solution Switching (`RoslynCodeLensMcpService`):** Automatically restores `RoslynCodeLens.Mcp` via MSBuild (`RestoreCodeLensMcpTool` target + `.config/dotnet-tools.json`), launches `dotnet tool run roslyn-codelens-mcp --allow-roll-forward` over stdio targeting `a2ui-agent-dotnet.slnx` by default, and attaches a strictly **read-only** `AIFunction` tool allowlist to `ChatOptions.Tools` only when `roslyn-codelens/v1` is selected (`FunctionInvokingChatClient` sits inside `A2uiChatClient`). Mutating refactoring tools (`apply_code_action`, `rename_symbol`, `change_signature`, `revoke_trust`, `rebuild_solution`) are excluded, while analyzer trust for newly loaded solutions requires explicit UI confirmation before calling `/api/codelens/solutions/trust`. Both solution loading (`/api/codelens/solutions/load`) and active chat tool calls stream reactive `@path`-bound `OperationProgress` A2UI surfaces.
- **Dual inference formats, retry & fallback (`A2uiChatClient`):** Switches between `ExpressFormatFactory` (`express` mode) and `DirectJsonFormatFactory` (`json` mode) per request via `ChatOptions.WithA2ui(...)`, feeds token deltas into `processor.OpenStream(wrapped: true, afterRejectedBlock: "continue")`, re-parses errors via `processor.ParseResponse(...)` for exact diagnostics, retries once, and falls back to DirectJson if Express fails a second time.
- **Progressive streaming & telemetry (`A2uiAguiAgent` + `A2uiProgressiveSurfaceSession` + `UseCopilotKit`):** Emits AG-UI `ACTIVITY_SNAPSHOT` / `ACTIVITY_DELTA` JSON patches using CopilotKit's `generative-ui-surface` envelope; the sample configures `PendingChildPlaceholderFactory` for Playground's `Blueprint` placeholders and `PlaygroundPipelineObserver` (`IA2uiAguiRunObserver`, including `OnToolCall` / `OnToolResult` for `data:start` / `data:done` Run-tab telemetry and `A2UI.Playground.Mcp` spans).
- **Decompilation (`MapA2uiExpressEndpoint`):** Resolves the catalog from `?catalogId=` or `createSurface.catalogId`, renames non-identifier IDs using `ExpressIdentifierNormalizer` and `A2uiCatalog.ComponentRefMap`, and decompiles A2UI 1.0 operations back to Express via `A2uiExpressDecompilerService`.

## Prerequisites

1. .NET 10 SDK (and optionally the [.NET Aspire CLI](https://aspire.dev/) for `aspire run`). `RoslynCodeLens.Mcp` restores automatically on build from `.config/dotnet-tools.json`.
2. Node.js >= 22 and `pnpm` (`pnpm@10`) *(not needed at runtime once built in static mode)*
3. OpenAI-compatible model credentials:
   ```powershell
   $env:OPENAI_ENDPOINT = "https://api.openai.com/v1"
   $env:OPENAI_MODEL    = "gpt-4o"
   $env:OPENAI_API_KEY  = "<your-api-key>"
   ```

Optional environment variables:

| Variable | Default | Purpose |
| --- | --- | --- |
| `PLAYGROUND_FRONTEND_URL` | `http://localhost:3100` (injected automatically by Aspire) | Upstream URL for the Next.js Playground frontend when proxying |
| `PLAYGROUND_FRONTEND_MODE` | `auto` (`auto` \| `proxy` \| `static`) | Force static file serving vs YARP proxy; `auto` serves static files in non-dev/Release mode when `PLAYGROUND_FRONTEND_URL` is unset |
| `PLAYGROUND_STATIC_PATH` | `wwwroot/` or `samples/A2UI.Playground/ClientApp/out/` | Override directory containing the Next.js static export (`pnpm build:static`) |
| `PLAYGROUND_CATALOG_PATH` | `samples/A2UI.Playground/ClientApp` `inference-catalog.json` | Override path to the Playground A2UI 1.0 catalog JSON |
| `CODELENS_ENABLED` | `true` | Enable or disable the stdio `roslyn-codelens-mcp` integration |
| `CODELENS_SOLUTION_PATH` | Auto-discovers `a2ui-agent-dotnet.slnx` | Override default `.sln`/`.slnx` solution opened when CodeLens starts |
| `CODELENS_CATALOG_PATH` | `samples/A2UI.Playground/ClientApp` `codelens-inference-catalog.json` | Override path to the Roslyn CodeLens A2UI 1.0 catalog JSON |
| `CODELENS_MCP_COMMAND` | `dotnet tool run roslyn-codelens-mcp --allow-roll-forward` | Custom command to launch `roslyn-codelens-mcp` |
| `ASPIRE_DASHBOARD_URL` | Derived from `A2UI.AppHost` `ASPNETCORE_URLS` when running via Aspire | Base URL for the Aspire Dashboard so the Playground **Run** tab links `TraceId` directly to `/traces/detail/{traceId}` (overridable with `PLAYGROUND_ASPIRE_DASHBOARD_URL`) |
| `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT` | `false` | Set to `true` to include LLM prompt and completion payloads in `Microsoft.Extensions.AI` OpenTelemetry spans |

## Running the Playground

### With .NET Aspire (recommended — includes OpenTelemetry Dashboard)

The repository includes `samples/A2UI.AppHost` and `samples/A2UI.ServiceDefaults`, which orchestrate both `A2UI.Playground` and the `samples/A2UI.Playground/ClientApp` Next.js frontend (installing `pnpm` dependencies on first run) and stream OpenTelemetry traces, metrics, and structured logs into the Aspire Dashboard.

From the repository root, launch with the Aspire CLI (`aspire.config.json` points to `samples/A2UI.AppHost/A2UI.AppHost.csproj`):

```powershell
aspire run
```

Or with `dotnet run` (no Aspire CLI required):

```powershell
dotnet run --project samples/A2UI.AppHost/A2UI.AppHost.csproj
```

Then:

1. Open the **Aspire Dashboard** URL printed in the console (default `http://localhost:15100`, or opens automatically on `F5` in Visual Studio).
2. If `OPENAI_ENDPOINT`, `OPENAI_MODEL`, and `OPENAI_API_KEY` are not already configured, the dashboard prompts for them (with the API key masked). Enter your values and check **Save to user secrets** so they persist locally outside source control (never put API keys in `launchSettings.json`).
3. Click the **A2UI Playground** endpoint on the `playground` resource to open the Playground UI.
4. Inspect **Traces**, **Metrics**, and **Structured Logs** in the dashboard to see end-to-end spans (`POST /api/copilotkit/agent/default/run` → `a2ui.chat` → `Microsoft.Extensions.AI` LLM stream → `a2ui.stream` → `a2ui.parse` → `a2ui.validate` → `a2ui.macro.expand` → `a2ui.decompile`), latency histograms, and retry/rejected-block counters.

Values already set as shell environment variables (`OPENAI_ENDPOINT`, `OPENAI_MODEL`, `OPENAI_API_KEY`) or pre-configured via `A2UI.AppHost` user secrets are resolved automatically without prompting:

```powershell
dotnet user-secrets --project samples/A2UI.AppHost set OPENAI_ENDPOINT "https://api.openai.com/v1"
dotnet user-secrets --project samples/A2UI.AppHost set OPENAI_MODEL "gpt-4o"
dotnet user-secrets --project samples/A2UI.AppHost set OPENAI_API_KEY "<your-api-key>"
```

### Static Hosting Mode (no Node/`pnpm` needed at runtime)

Build the static Next.js export once (either into `samples/A2UI.Playground/ClientApp/out` or add `-- --wwwroot` to copy into `samples/A2UI.Playground/wwwroot`):

```powershell
pnpm --dir samples/A2UI.Playground/ClientApp build:static
```

Then run the .NET backend alone (automatically uses static export in Release/Production, or via `--launch-profile static`):

```powershell
dotnet run -c Release --project samples/A2UI.Playground/A2UI.Playground.csproj
# or:
.\samples\A2UI.Playground\Start-Playground.ps1 -Static
```

### Single-command PowerShell launcher (HMR dev mode, without Aspire)

From the repository root:

```powershell
.\samples\A2UI.Playground\Start-Playground.ps1
```

Then open **http://localhost:5100** in your browser. The launcher installs frontend dependencies on first run if needed, starts the Next.js dev server on `:3100`, starts the .NET host on `:5100`, and stops both on `Ctrl+C`.

### Running in two terminals (HMR dev mode)

Terminal 1 (Next.js frontend):

```powershell
cd samples\A2UI.Playground\ClientApp
pnpm install
pnpm exec next dev --port 3100
```

Terminal 2 (.NET backend + YARP proxy):

```powershell
dotnet run --project samples/A2UI.Playground/A2UI.Playground.csproj
```

Open **http://localhost:5100**.

## Example Prompts

Copy and paste any of these prompts into the Playground to exercise the catalog's charts, maps, interactive forms, flashcards, math, timelines, and streaming Express compilation:

### Data Viz & Dashboards

1. **Cloud Incident War Room** (`PulseIndicator`, `StatGroup`, `LineChart`, `Heatmap`, `Timeline`, `Alert`)
   > Build a live Kubernetes production incident war room dashboard for a `payments-api` latency spike: an error callout banner with a live pulse indicator, 4 KPI stats (p99 latency, error rate, pods restarting, requests/sec), a 60-minute latency line chart, a region-by-AZ error heatmap, and an incident response timeline with a "Trigger Rollback" button.

2. **Personal Finance & Cash-Flow Breakdown** (`SankeyChart`, `Gauge`, `AreaChart`, `ReceiptCard`, `DataTable`)
   > Create a monthly personal finance overview with a Sankey diagram showing $8,500 net income flowing into housing, taxes, food, investments, and savings; a savings-rate gauge; a 6-month net worth area chart; and a searchable table of recent transactions plus a highlighted receipt card for a $142.80 grocery run.

3. **Crypto / Equities Trading Terminal** (`StockTicker`, `CandlestickChart`, `Treemap`, `RadialProgress`, `SegmentedControl`, `Form`)
   > Design a compact trading desk view for NVDA, MSFT, and AAPL with live stock tickers, a 14-day OHLC candlestick chart, a portfolio allocation treemap, a risk-score radial progress meter, and an interactive Buy/Sell order form with a quantity slider and limit-price toggle.

### Interactive Apps & Tools

4. **Interactive Cloud Cost Calculator** (`Form`, `Slider`, `SegmentedControl`, `Switch`, `StatGroup`, `BarChart`)
   > Build an interactive LLM API cost estimator where I can pick a model tier with a segmented control, adjust monthly input/output token sliders, toggle prompt caching and batch API switches, and see estimated monthly spend, cost-per-request stats, and a provider comparison bar chart.

5. **Spaced-Repetition Study Deck** (`FlashcardFlip`, `Math`, `CodeBlock`, `Progress`, `Rating`, `Kbd`)
   > Create a C# & Algorithms study session card: show session progress at the top, a flippable flashcard explaining Big-O amortized complexity with a LaTeX math formula on the front and a C# `List<T>` growth code block on the back, keyboard shortcut badges (`Space` to flip, `1`–`4` to rate), and a difficulty rating control.

6. **Interactive Feature Comparison Matrix** (`ComparisonTable`, `Tabs`, `Badge`, `RadarChart`, `Accordion`)
   > Build a comparison guide for .NET AI Agent frameworks (Microsoft Agent Framework, Semantic Kernel, LangChain, CrewAI) with tabs for "Overview", "Benchmarks", and "FAQ": include a feature comparison table with status badges, a 5-axis capability radar chart (Streaming, Tool Calling, Observability, Type Safety, Ecosystem), and an FAQ accordion.

### Maps, Travel & Lifestyle

7. **Tokyo 3-Day Food & Architecture Itinerary** (`RouteMap`, `Agenda`, `PlaceList`, `LocationCard`, `WeatherCard`, `Tabs`)
   > Plan a 3-day Tokyo itinerary in tabbed days with a route map connecting Shibuya, Yanaka, and Tsukiji, a Tokyo weather card, a time-slotted daily agenda, and a curated place list with ratings and location cards for coffee, ramen, and museums.

8. **Interactive Sourdough Recipe Workbench** (`RecipeCard`, `Slider`, `CheckBox`, `Timeline`, `Callout`, `TagList`)
   > Create an interactive artisan sourdough bread guide with a recipe summary card, a hydration percentage slider (65%–85%) and loaf count selector, a checkable ingredients list, a fermentation timeline from autolyse to bake, and a chef's tip callout.

### Stress-Testing Streaming & Express DSL

9. **Multi-Surface Dense Analytics Report** *(great for watching progressive `Blueprint` frames and Express compilation logs)*
   > Build a comprehensive SaaS Q3 board deck with 4 tabs: Executive Summary (KPI stat group + revenue area chart + cohort heatmap), Sales Funnel (Sankey chart + deal stage bar chart), Product Health (NPS gauge + feature usage scatter plot + top accounts data table), and Risks & Next Steps (callouts + timeline + follow-up action chips).

10. **Follow-Up Mutation Test** *(run right after any prompt above to test incremental updates)*
    > Add a dark-mode alert callout at the top summarizing the key takeaway, convert the main table into a compact key-value summary, and add 3 follow-up suggestion chips at the bottom.

### Roslyn CodeLens (.NET Workspace Analysis)

Switch the Composer's catalog picker to **Roslyn CodeLens v1** (using `a2ui-agent-dotnet.slnx` by default, or load any `.sln`/`.slnx` via the **Solution** pill with live `OperationProgress` streaming and explicit analyzer trust confirmation), then run prompts such as:

11. **Solution Health Dashboard** (`ProjectHealthCard`, `BarChart`)
    > Give me a health dashboard of this solution across all projects

12. **Complexity Hotspots & Refactoring Rank** (`ComplexityHotspot`)
    > Find the top 10 most complex methods and rank refactoring priorities

13. **Project Dependency Graph & Cycles** (`DependencyGraph`)
    > Show project dependency graph and check for circular dependencies

14. **Untested Public Hotspots & Skeletons** (`TestGapActionCard`, `CodeBlock`)
    > Which public methods with complexity >= 5 have no test coverage? Suggest test skeletons for the top one

15. **Source Generators & DI Registrations** (`DiBindingCard`, `SymbolCard`)
    > Inspect source generators and DI registrations for A2UI services

16. **Async, Disposable & Compiler Diagnostics** (`DiagnosticList`)
    > Check for async violations, disposable misuse, and compiler diagnostics

## Observability

- **Aspire Dashboard (`samples/A2UI.ServiceDefaults` + `samples/A2UI.AppHost`):** `A2uiPlayground.Sample` calls `builder.AddServiceDefaults()`, `app.MapDefaultEndpoints()`, and wraps its `IChatClient` with `.AsBuilder().UseOpenTelemetry(...)`. `A2UI.ServiceDefaults` subscribes OpenTelemetry tracing and metrics to `A2uiDiagnostics.ActivitySourceName`, `A2uiDiagnostics.MeterName` (`"A2UI.AgentSdk"`), `RoslynCodeLensMcpService.McpActivitySourceName` (`"A2UI.Playground.Mcp"`), and `Microsoft.Extensions.AI` (`"*Microsoft.Extensions.AI"`), exporting traces, histograms, counters, and structured logs over OTLP to the Aspire Dashboard whenever `OTEL_EXPORTER_OTLP_ENDPOINT` is configured.
- **Structured console logging:** `CatalogService` passes `ILoggerFactory` into `CatalogConfig`, `A2uiGenerator`, and `ExpressDecompiler`. `appsettings.Development.json` sets `A2UI.AgentSdk` and `A2uiPlayground.Sample` to `Debug` (and `Yarp.ReverseProxy` / `Microsoft.AspNetCore` to `Warning`), so the console clearly shows catalog loading, processor creation (`express` vs `direct_json`), streaming parser open/close stats, compile retries/fallbacks, and `/api/express` decompilations.
- **Zero-dependency library instrumentation:** `A2UI.AgentSdk` itself emits `System.Diagnostics.ActivitySource` spans and `System.Diagnostics.Metrics.Meter` instruments with zero OpenTelemetry package dependencies; any host can subscribe via `.AddSource(A2uiDiagnostics.ActivitySourceName)` and `.AddMeter(A2uiDiagnostics.MeterName)`.

## Automated Tests

```powershell
dotnet test tests/A2uiPlayground.Sample.Tests/A2uiPlayground.Sample.Tests.csproj
dotnet test tests/A2UI.Hosting.AGUI.Tests/A2UI.Hosting.AGUI.Tests.csproj
dotnet test tests/A2UI.AgentSdk.Tests/A2UI.AgentSdk.Tests.csproj --filter CopilotKitPlaygroundCatalogTests
```
