# Surfacekraft Playground (.NET Backend via MAF AG-UI)

This sample runs the [Surfacekraft Playground](ClientApp) frontend against a .NET backend powered by:

- **`Surfacekraft.A2ui.Extensions.AI`** (`A2uiChatClient` / `ChatClientBuilderExtensions.UseA2ui(...)` delegating `IChatClient` middleware for prompt snippet injection, streaming parsing, macro expansion, compile retries, Express-to-DirectJson fallback, and OpenTelemetry diagnostics)
- **`Surfacekraft.A2ui.Hosting.AgUi`** (generic AG-UI hosting: `A2uiAguiAgent` with per-run `CatalogResolver` & `ConfigureChatOptions`, `A2uiSurfaceEmitter`, `A2uiPendingChildFrameBuilder`, `A2uiProgressiveSurfaceSession`, `AguiActivityMessageMiddleware`, `ActiveRunRegistry`, `IA2uiAguiRunObserver`, and `MapA2uiExpressEndpoint`)
- **`Surfacekraft.A2ui.AgentSdk`** (`FileSystemCatalogProvider`, `CatalogConfig`, multi-catalog `A2uiGenerator`, `ExpressFormatFactory`, `DirectJsonFormatFactory`, `MacroExpander`, and `ExpressDecompiler`)
- **[`Glider` Roslyn MCP](https://glidermcp.com/)** (`glider@*` invoked via `dotnet tool exec` over stdio using `ModelContextProtocol`, verified incrementally during build when `VerifyGliderTool != 'false'` and active when **Code Analyzer v1** is selected)
- **`Yarp.ReverseProxy` development proxy or Static Export** forwarding non-API browser traffic and Next.js HMR WebSockets to the Next.js dev server during development, or serving the pre-built Next.js static export (`samples/Surfacekraft.A2ui.Playground/ClientApp/out` / `wwwroot`) outside development. YARP is not registered in non-development environments.

## Architecture

```
Browser (http://localhost:5100)
   │
   ├── POST /api/agui/agent/default/run             ──▶ MapAGUIServer (A2uiPlaygroundAgent : A2uiAguiAgent)
   ├── GET  /api/agui/info                          ──▶ Minimal API (AG-UI agent metadata)
   ├── POST /api/agui/agent/{id}/connect            ──▶ Minimal API (idle SSE stream)
   ├── POST /api/agui/agent/{id}/stop/{tid}         ──▶ Minimal API (ActiveRunRegistry cancellation)
   ├── GET  /api/models                             ──▶ Minimal API (configured provider profiles, availability, default model)
   ├── GET  /api/providers                          ──▶ Minimal API (unified model provider registry: env, seeded, and user profiles)
   ├── POST /api/providers                          ──▶ Minimal API (add, update, patch, delete, test, and set default provider)
   ├── GET  /api/catalog                            ──▶ Minimal API (Playground + Code Analyzer + Basic catalogs & PromptSnippets)
   ├── GET  /api/mcp/servers                          ──▶ Minimal API (unified MCP server registry: Glider, seeded, and user stdio/HTTP servers)
   ├── POST /api/mcp/servers                          ──▶ Minimal API (add, test, reconnect, patch, delete, and import JSON MCP servers)
   ├── GET  /api/code-analyzer/workspace            ──▶ Minimal API (MCP connection readiness, active workspace, file watcher status)
   ├── POST /api/code-analyzer/workspace/load       ──▶ Minimal API (SSE A2UI OperationProgress + Glider load)
   ├── POST /api/code-analyzer/workspace/reload     ──▶ Minimal API (SSE A2UI OperationProgress + Glider reload)
   ├── POST /api/code-analyzer/workspace/unload     ──▶ Minimal API (unload active workspace)
   ├── POST /api/csharp                             ──▶ Minimal API (A2UI 1.0 JSON -> PlaygroundCatalog / CodeAnalyzerCatalog C#)
   ├── POST /api/express                            ──▶ MapA2uiExpressEndpoint (catalog-aware ExpressDecompiler)
   └── /{**catch-all}                               ──▶ Static export (non-development) or YARP development proxy ──▶ Next.js (:3100)
```

### How the Libraries Are Exercised

- **Multi-catalog loading & server-side macros (`CatalogService`, `PlaygroundMacros`, `CodeAnalyzerMacros`):** Loads both `inference-catalog.json` (`playground/v1`, 122 primitives + `FlightCard`/`ProductCard` macros) and `code-analyzer-inference-catalog.json` (`code-analyzer/v1`, 117 primitives including `GraphView`, `SymbolCard`, `DependencyGraph`, `DiagnosticList`, `HierarchyTree`, `ApiDiffList` + 7 Code Analyzer macros: `OperationProgress`, `McpErrorNotice`, `ProjectHealthCard`, `ComplexityHotspot`, `PackageDriftCard`, `SemanticQueryBuilder`, `DiffPreviewCard`) onto a single `A2uiGenerator`. Per-run negotiation uses `A2uiAguiAgentOptions.CatalogResolver`, `RendererCapabilitiesResolver`, and `ConfigureChatOptions`.
- **Multi-provider model registry & per-run routing (`IModelProviderRegistry` / `ModelProviderRegistryService` / `ModelProviderRoutingChatClient`):** Unifies the optional `OPENAI_*` environment slot, `appsettings.json`-seeded profiles (`Providers:Profiles`), and runtime user-configured OpenAI-compatible providers persisted to `playground-providers.json`. Evaluates `${ENV_VAR}` placeholders, allows keyless loopback endpoints (Ollama / LM Studio / vLLM), masks API keys as `••••`, tests connections on demand, and routes each run's `IChatClient` (with per-provider `ChatClient` vs stateless `ResponsesClient`) based on the model picked in the Playground UI.
- **Unified MCP server registry (`IMcpServerRegistry` / `McpServerRegistryService`) & built-in Glider (`ICodeAnalyzerMcpService` / `GliderMcpService`):** Manages the built-in Glider Roslyn MCP (verified incrementally via `VerifyGliderMcpTool`, strict read-only allowlist + `ReadOnlyDiffPreviewMcpTool` wrappers for `organize_usings` and `format_document`, defaulting to `code-analyzer/v1`), optional `appsettings.json` seeded servers (`Mcp:Servers`), and user-configured local `stdio` and remote `Streamable HTTP` / `SSE` MCP servers persisted to the user profile (`playground-mcp.json`). Supports per-server catalog scoping (`all`, `playground`, `code-analyzer`), per-tool enable/disable denylists, MCP tool annotation badges, optional per-server system prompt instructions, automatic `{serverId}__{toolName}` collision disambiguation, `${ENV_VAR}` expansion with masked secret API responses, live `OperationProgress` A2UI streaming during tool calls in both catalogs, and `Surfacekraft.A2ui.Playground.Mcp` OpenTelemetry spans.
- **Dual inference formats, retry & fallback (`A2uiChatClient`):** Switches between `ExpressFormatFactory` (`express` mode) and `DirectJsonFormatFactory` (`json` mode) per request via `ChatOptions.WithA2ui(...)`, feeds token deltas into `processor.OpenStream(wrapped: true, afterRejectedBlock: "continue")`, re-parses errors via `processor.ParseResponse(...)` for exact diagnostics, retries once, and falls back to DirectJson if Express fails a second time.
- **Progressive streaming & telemetry (`A2uiAguiAgent` + `A2uiProgressiveSurfaceSession`):** Emits AG-UI `ACTIVITY_SNAPSHOT` / `ACTIVITY_DELTA` JSON patches using the standard `a2ui-surface` activity envelope (`A2uiSurfaceEnvelopeOptions.Default`); the sample configures `PendingChildPlaceholderFactory` for Playground's `Blueprint` placeholders and `PlaygroundPipelineObserver` (`IA2uiAguiRunObserver`, including `OnToolCall` / `OnToolResult` for `data:start` / `data:done` Run-tab telemetry and `Surfacekraft.A2ui.Playground.Mcp` spans).
- **Decompilation (`MapA2uiExpressEndpoint`):** Resolves the catalog from `?catalogId=` or `createSurface.catalogId`, renames non-identifier IDs using `ExpressIdentifierNormalizer` and `A2uiCatalog.ComponentRefMap`, and decompiles A2UI 1.0 operations back to Express via `A2uiExpressDecompilerService`.

## Prerequisites

1. .NET 10 SDK+ (and optionally the [.NET Aspire CLI](https://aspire.dev/) for `aspire run`). **Glider** requires .NET 10 SDK+ (`dotnet tool exec` downloads/verifies `glider@*` on build unless `-p:VerifyGliderTool=false` is passed); note that Glider is free for OSS/non-commercial use and Glider NuGet packages expire 90 days after release (the incremental stamp can be refreshed with `-p:ForceVerifyGliderTool=true`).
2. Node.js >= 22 and `pnpm` (`pnpm@10`) *(not needed at runtime once built in static mode)*
3. OpenAI-compatible model credentials (via environment variables, `Providers:Profiles` in `appsettings.json`, or the runtime **Model providers** drawer):
   ```powershell
   $env:OPENAI_ENDPOINT = "https://api.openai.com/v1"
   $env:OPENAI_MODEL    = "gpt-4o"
   $env:OPENAI_API_KEY  = "<your-api-key>"
   ```

Optional environment variables:

| Variable | Default | Purpose |
| --- | --- | --- |
| `OPENAI_API_MODE` | `chat` (`chat` \| `responses`) | Select the OpenAI .NET client API for the `OPENAI_*` environment provider: `chat` uses `GetChatClient` (`/v1/chat/completions`) for broadest endpoint compatibility; `responses` uses `GetResponsesClient` (`/v1/responses`, stateless with `store: false`) for newer reasoning/agentic OpenAI & Azure Foundry models |
| `PLAYGROUND_DEFAULT_PROVIDER_ID` | First available provider | Override the initial default provider/model id (unless overridden interactively in `playground-providers.json`) |
| `PLAYGROUND_PROVIDERS_CONFIG_PATH` | `%LOCALAPPDATA%/Surfacekraft/playground-providers.json` (Windows) / `~/.config/surfacekraft/playground-providers.json` (Unix) | Override path for persisted runtime user model providers, default choice, and seeded/env overrides |
| `PLAYGROUND_FRONTEND_URL` | `http://localhost:3100` (injected automatically by Aspire) | Upstream URL for the Next.js Playground frontend when proxying |
| `PLAYGROUND_OPEN_BROWSER` | `true` (disabled in CI, containers, and headless Linux) | When running `Surfacekraft.A2ui.AppHost`, set to `false` to disable opening the Playground URL automatically once ready |
| `PLAYGROUND_FRONTEND_MODE` | `auto` (`auto` \| `proxy` \| `static`) | Select frontend hosting during development; `proxy` uses the Next.js dev server and `static` uses a pre-built export. Non-development environments always use static hosting. |
| `PLAYGROUND_STATIC_PATH` | `wwwroot/` or `samples/Surfacekraft.A2ui.Playground/ClientApp/out/` | Override directory containing the Next.js static export (`pnpm build:static`) |
| `PLAYGROUND_CATALOG_PATH` | `samples/Surfacekraft.A2ui.Playground/ClientApp` `inference-catalog.json` | Override path to the Playground A2UI 1.0 catalog JSON |
| `CODE_ANALYZER_ENABLED` | `true` | Enable or disable the stdio Glider Roslyn MCP integration |
| `CODE_ANALYZER_SOLUTION_PATH` | Auto-discovers `Surfacekraft.slnx` | Override default `.sln`/`.slnx`/`.csproj` workspace opened when Glider starts |
| `CODE_ANALYZER_CATALOG_PATH` | `samples/Surfacekraft.A2ui.Playground/ClientApp` `code-analyzer-inference-catalog.json` | Override path to the Code Analyzer A2UI 1.0 catalog JSON |
| `CODE_ANALYZER_MCP_COMMAND` | `dotnet tool exec "glider@*"` (flags added dynamically) | Custom command to launch the Code Analyzer MCP server |
| `CODE_ANALYZER_NO_WATCH` | `false` | Set to `true` to disable Glider's background file watcher (`--no-watch`) |
| `PLAYGROUND_MCP_CONFIG_PATH` | `%LOCALAPPDATA%/Surfacekraft/playground-mcp.json` (Windows) / `~/.config/surfacekraft/playground-mcp.json` (Unix) | Override path for persisted user MCP server definitions and local Glider/seeded overrides |
| `PLAYGROUND_MCP_ALLOW_STDIO` | `true` | Set to `false` to disable spawning user-configured local `stdio` MCP servers (remote HTTP/SSE servers remain enabled) |
| `PLAYGROUND_MCP_CONNECT_TIMEOUT_SECONDS` | `30` | Timeout in seconds for connecting to a custom MCP server and discovering tools |
| `PLAYGROUND_MCP_TOOL_TIMEOUT_SECONDS` | `60` | Per-invocation timeout in seconds for custom MCP tool calls |
| `ASPIRE_DASHBOARD_URL` | Derived from `Surfacekraft.A2ui.AppHost` `ASPNETCORE_URLS` when running via Aspire | Base URL for the Aspire Dashboard so the Playground **Run** tab links `TraceId` directly to `/traces/detail/{traceId}` (overridable with `PLAYGROUND_ASPIRE_DASHBOARD_URL`) |
| `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT` | `false` | Set to `true` to include LLM prompt and completion payloads in `Microsoft.Extensions.AI` OpenTelemetry spans |

### Configuring Multiple Model Providers

Open **Design → Model providers** (or click **Manage providers…** in the composer's model picker) to manage models at runtime:

- **Add, edit, toggle, test, and switch defaults at runtime:** Configure OpenAI, OpenRouter, Azure AI Foundry, or local loopback servers (Ollama, LM Studio, vLLM — no API key required on loopback addresses), test connectivity before saving, and toggle `chat` vs stateless `responses` mode per provider.
- **Secret handling:** API keys are masked as `••••` in API responses and preserved across edits; `${ENV_VAR}` placeholders (for example `${OPENROUTER_API_KEY}`) expand from the backend process environment, and any missing env vars surface directly as unavailable reasons in the model picker.
- **Optional `appsettings.json` seeding:** Pre-configure read-only shared provider profiles under `Providers:Profiles` (all `OPENAI_*`, seeded, and user profiles coexist):
  ```json
  {
    "Providers": {
      "DefaultProviderId": "openai-gpt5",
      "Profiles": [
        {
          "Id": "openai-gpt5",
          "Label": "GPT-5 (Responses)",
          "Endpoint": "https://api.openai.com/v1",
          "Model": "gpt-5",
          "ApiKey": "${OPENAI_API_KEY}",
          "ApiMode": "responses",
          "Note": "OpenAI"
        },
        {
          "Id": "ollama-local",
          "Label": "Qwen 3 (Local)",
          "Endpoint": "http://127.0.0.1:11434/v1",
          "Model": "qwen3:8b",
          "ApiMode": "chat",
          "Note": "Ollama"
        }
      ]
    }
  }
  ```

### Configuring Custom MCP Servers

Click the **MCP** pill in the Playground hero/header (or **Design → MCP servers** in the composer) to open the MCP Servers drawer:

- **Add local `stdio` or remote `HTTP` / `SSE` servers** with custom arguments, working directory, environment variables, HTTP headers (e.g., `Authorization: Bearer ${MY_TOKEN}`), catalog scope (`All catalogs`, `UI Playground`, or `Code Analyzer`), optional per-server agent instructions, and **Test connection** before saving.
- **Import JSON** accepts standard `{ "mcpServers": { ... } }` (Claude Desktop / Cursor) or `{ "servers": { ... } }` (VS Code) snippets with a parsed preview and skip/overwrite conflict control.
- **Per-tool control & annotations:** Expand any server (including built-in Glider) to enable/disable individual tools and inspect MCP tool annotations (`read-only`, `destructive`, `idempotent`, `open-world`). Colliding tool names across active servers are automatically prefixed as `{serverId}__{toolName}`.
- **Secret handling:** Sensitive env/header keys (`Authorization`, `*Token*`, `*Key*`, `*Secret*`, `*Password*`) are masked as `••••` in API responses and preserved across edits; `${ENV_VAR}` references are expanded from the backend process environment at connect time.
- **Optional `appsettings.json` seeding:** Pre-configure read-only team servers under `Mcp:Servers`:
  ```json
  {
    "Mcp": {
      "Servers": [
        {
          "Id": "context7",
          "Name": "Context7 Docs",
          "Transport": "http",
          "Url": "https://mcp.context7.com/mcp",
          "CatalogScope": "all",
          "Enabled": true
        }
      ]
    }
  }
  ```

## Running the Playground

### With .NET Aspire (recommended — includes OpenTelemetry Dashboard)

The repository includes `samples/Surfacekraft.A2ui.AppHost` and `samples/Surfacekraft.A2ui.ServiceDefaults`, which orchestrate both `Surfacekraft.A2ui.Playground` and the `samples/Surfacekraft.A2ui.Playground/ClientApp` Next.js frontend (installing `pnpm` dependencies on first run) and stream OpenTelemetry traces, metrics, and structured logs into the Aspire Dashboard.

From the repository root, launch with the Aspire CLI (`aspire.config.json` points to `samples/Surfacekraft.A2ui.AppHost/Surfacekraft.A2ui.AppHost.csproj`):

```powershell
aspire run
```

Or with `dotnet run` (no Aspire CLI required):

```powershell
dotnet run --project samples/Surfacekraft.A2ui.AppHost/Surfacekraft.A2ui.AppHost.csproj
```

Then:

1. If `OPENAI_ENDPOINT`, `OPENAI_MODEL`, and `OPENAI_API_KEY` are not already configured, open the **Aspire Dashboard** URL printed in the console (default `http://localhost:15100`) and enter them when prompted. Check **Save to user secrets** so they persist locally outside source control (never put API keys in `launchSettings.json`).
2. Once the `playground` resource is healthy, the AppHost logs its URL and opens the **A2UI Playground** automatically in your default browser (set `PLAYGROUND_OPEN_BROWSER=false` to disable). The internal `playground-frontend` dev server URL is hidden from the dashboard summary table and remains available under `playground-frontend`'s **Details** view if needed.
3. Inspect **Traces**, **Metrics**, and **Structured Logs** in the dashboard to see end-to-end spans (`POST /api/agui/agent/default/run` → `a2ui.chat` → `Microsoft.Extensions.AI` LLM stream → `a2ui.stream` → `a2ui.parse` → `a2ui.validate` → `a2ui.macro.expand` → `a2ui.decompile`), latency histograms, and retry/rejected-block counters.

Values already set as shell environment variables (`OPENAI_ENDPOINT`, `OPENAI_MODEL`, `OPENAI_API_KEY`) or pre-configured via `Surfacekraft.A2ui.AppHost` user secrets are resolved automatically without prompting:

```powershell
dotnet user-secrets --project samples/Surfacekraft.A2ui.AppHost set OPENAI_ENDPOINT "https://api.openai.com/v1"
dotnet user-secrets --project samples/Surfacekraft.A2ui.AppHost set OPENAI_MODEL "gpt-4o"
dotnet user-secrets --project samples/Surfacekraft.A2ui.AppHost set OPENAI_API_KEY "<your-api-key>"
```

### Static Hosting Mode (no Node/`pnpm` needed at runtime)

Build the static Next.js export once (either into `samples/Surfacekraft.A2ui.Playground/ClientApp/out` or add `-- --wwwroot` to copy into `samples/Surfacekraft.A2ui.Playground/wwwroot`):

```powershell
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp build:static
```

Then run the .NET backend alone (automatically uses static export in Release/Production, or via `--launch-profile static`):

```powershell
dotnet run -c Release --project samples/Surfacekraft.A2ui.Playground/Surfacekraft.A2ui.Playground.csproj
# or:
.\samples\Surfacekraft.A2ui.Playground\Start-Playground.ps1 -Static
```

### Single-command PowerShell launcher (HMR dev mode, without Aspire)

From the repository root:

```powershell
.\samples\Surfacekraft.A2ui.Playground\Start-Playground.ps1
```

Then open **http://localhost:5100** in your browser. The launcher installs frontend dependencies on first run if needed, starts the Next.js dev server on `:3100`, starts the .NET host on `:5100`, and stops both on `Ctrl+C`.

### Running in two terminals (HMR dev mode)

Terminal 1 (Next.js frontend):

```powershell
cd samples\Surfacekraft.A2ui.Playground\ClientApp
pnpm install
pnpm exec next dev --port 3100
```

Terminal 2 (.NET backend with the development proxy):

```powershell
dotnet run --project samples/Surfacekraft.A2ui.Playground/Surfacekraft.A2ui.Playground.csproj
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

4. **Microservices Architecture & Failure Topology** (`GraphView`, `StatGroup`, `Callout`)
   > Visualize a cloud e-commerce microservices architecture as an interactive layered GraphView (API Gateway, Auth, Orders, Inventory, Event Bus, Billing Worker, Notifier, Audit Ledger) with grouped nodes, labeled sync and dashed async edges, a highlighted Event Bus bottleneck, plus 3 service health KPI stats and an incident callout.

### Interactive Apps & Tools

5. **Interactive Cloud Cost Calculator** (`Form`, `Slider`, `SegmentedControl`, `Switch`, `StatGroup`, `BarChart`)
   > Build an interactive LLM API cost estimator where I can pick a model tier with a segmented control, adjust monthly input/output token sliders, toggle prompt caching and batch API switches, and see estimated monthly spend, cost-per-request stats, and a provider comparison bar chart.

6. **Spaced-Repetition Study Deck** (`FlashcardFlip`, `Math`, `CodeBlock`, `Progress`, `Rating`, `Kbd`)
   > Create a C# & Algorithms study session card: show session progress at the top, a flippable flashcard explaining Big-O amortized complexity with a LaTeX math formula on the front and a C# `List<T>` growth code block on the back, keyboard shortcut badges (`Space` to flip, `1`–`4` to rate), and a difficulty rating control.

7. **Interactive Feature Comparison Matrix** (`ComparisonTable`, `Tabs`, `Badge`, `RadarChart`, `Accordion`)
   > Build a comparison guide for .NET AI Agent frameworks (Microsoft Agent Framework, Semantic Kernel, LangChain, CrewAI) with tabs for "Overview", "Benchmarks", and "FAQ": include a feature comparison table with status badges, a 5-axis capability radar chart (Streaming, Tool Calling, Observability, Type Safety, Ecosystem), and an FAQ accordion.

### Maps, Travel & Lifestyle

8. **Tokyo 3-Day Food & Architecture Itinerary** (`RouteMap`, `Agenda`, `PlaceList`, `LocationCard`, `WeatherCard`, `Tabs`)
   > Plan a 3-day Tokyo itinerary in tabbed days with a route map connecting Shibuya, Yanaka, and Tsukiji, a Tokyo weather card, a time-slotted daily agenda, and a curated place list with ratings and location cards for coffee, ramen, and museums.

9. **Interactive Sourdough Recipe Workbench** (`RecipeCard`, `Slider`, `CheckBox`, `Timeline`, `Callout`, `TagList`)
   > Create an interactive artisan sourdough bread guide with a recipe summary card, a hydration percentage slider (65%–85%) and loaf count selector, a checkable ingredients list, a fermentation timeline from autolyse to bake, and a chef's tip callout.

### Stress-Testing Streaming & Express DSL

10. **Multi-Surface Dense Analytics Report** *(great for watching progressive `Blueprint` frames and Express compilation logs)*
    > Build a comprehensive SaaS Q3 board deck with 4 tabs: Executive Summary (KPI stat group + revenue area chart + cohort heatmap), Sales Funnel (Sankey chart + deal stage bar chart), Product Health (NPS gauge + feature usage scatter plot + top accounts data table), and Risks & Next Steps (callouts + timeline + follow-up action chips).

11. **Follow-Up Mutation Test** *(run right after any prompt above to test incremental updates)*
    > Add a dark-mode alert callout at the top summarizing the key takeaway, convert the main table into a compact key-value summary, and add 3 follow-up suggestion chips at the bottom.

### Code Analyzer (.NET Workspace Analysis powered by Glider)

Switch the Composer's catalog picker to **Code Analyzer v1** (using `Surfacekraft.slnx` by default, or load/reload/unload any `.sln`/`.slnx`/`.csproj` via the **Workspace** pill with live `OperationProgress` streaming and file-watcher status), then run prompts such as:

12. **Codebase Health & Project Footprint** (`ProjectHealthCard`, `Treemap`, `ScatterChart`)
    > Give me a codebase health dashboard across all projects: complexity hotspots, unused symbols, analyzer warnings, and a Treemap of project size plus a complexity vs lines-of-code scatter chart

13. **Diagnostic Matrix & Rule Hotspots** (`diagnostic_hotspots`, `get_diagnostics`, `Heatmap`, `DiagnosticList`)
    > Analyze compiler and analyzer diagnostics across the solution, show a project-by-severity or rule Heatmap, KPI stats, and the top diagnostic findings

14. **NuGet Package Drift & Unused References** (`find_package_consolidation_candidates`, `PackageDriftCard`, `DataTable`)
    > Audit NuGet package version drift across projects, list consolidation candidates with PackageDriftCard, and check for unused project references

15. **Semantic Query Builder & Dry-Run Diff Preview** (`SemanticQueryBuilder`, `DiffPreviewCard`)
    > Open a SemanticQueryBuilder preloaded with the solution's projects so I can search symbols, and also preview a dry-run organize_usings or format_document diff on a file with diagnostics

16. **Async CancellationToken Audit & Complexity Hotspots** (`semantic_query`, `analyze_complexity`, `ComplexityHotspot`, `BarChart`)
    > Find async methods missing a CancellationToken parameter alongside the top cyclomatic complexity hotspots, ranked with ComplexityHotspot cards and a chart

17. **Project Graph, Hierarchy & Git Change Impact** (`get_project_graph`, `get_type_hierarchy`, `changed_symbols`, `analyze_change_impact`, `DependencyGraph`, `HierarchyTree`, `ApiDiffList`)
    > Show the solution project dependency graph, check for cycles, inspect A2uiChatClient's hierarchy, and analyze Git worktree changed symbols and their change impact

## Observability

- **Aspire Dashboard (`samples/Surfacekraft.A2ui.ServiceDefaults` + `samples/Surfacekraft.A2ui.AppHost`):** `Surfacekraft.A2ui.Playground` calls `builder.AddServiceDefaults()`, `app.MapDefaultEndpoints()`, and wraps its `IChatClient` with `.AsBuilder().UseOpenTelemetry(...)`. `Surfacekraft.A2ui.ServiceDefaults` subscribes OpenTelemetry tracing and metrics to `A2uiDiagnostics.ActivitySourceName`, `A2uiDiagnostics.MeterName` (`"Surfacekraft.A2ui.AgentSdk"`), `GliderMcpService.McpActivitySourceName` (`"Surfacekraft.A2ui.Playground.Mcp"`), and `Microsoft.Extensions.AI` (`"*Microsoft.Extensions.AI"`), exporting traces, histograms, counters, and structured logs over OTLP to the Aspire Dashboard whenever `OTEL_EXPORTER_OTLP_ENDPOINT` is configured.
- **Structured console logging:** `CatalogService` passes `ILoggerFactory` into `CatalogConfig`, `A2uiGenerator`, and `ExpressDecompiler`. `appsettings.Development.json` sets `Surfacekraft.A2ui.AgentSdk` and `Surfacekraft.A2ui.Playground` to `Debug` (and the development proxy / `Microsoft.AspNetCore` categories to `Warning`), so the console clearly shows catalog loading, processor creation (`express` vs `direct_json`), streaming parser open/close stats, compile retries/fallbacks, and `/api/express` decompilations.
- **Zero-dependency library instrumentation:** `Surfacekraft.A2ui.AgentSdk` itself emits `System.Diagnostics.ActivitySource` spans and `System.Diagnostics.Metrics.Meter` instruments with zero OpenTelemetry package dependencies; any host can subscribe via `.AddSource(A2uiDiagnostics.ActivitySourceName)` and `.AddMeter(A2uiDiagnostics.MeterName)`.

## Automated Tests

```powershell
dotnet test tests/Surfacekraft.A2ui.Playground.Tests/Surfacekraft.A2ui.Playground.Tests.csproj
dotnet test tests/Surfacekraft.A2ui.Hosting.AgUi.Tests/Surfacekraft.A2ui.Hosting.AgUi.Tests.csproj
dotnet test tests/Surfacekraft.A2ui.AgentSdk.Tests/Surfacekraft.A2ui.AgentSdk.Tests.csproj --filter CopilotKitPlaygroundCatalogTests
```

## Credits & Third-Party Notices

The [`ClientApp`](ClientApp) frontend was originally forked from CopilotKit's [`a2ui-playground`](https://github.com/CopilotKit/CopilotKit/tree/main/examples/showcases/a2ui-playground) showcase (MIT License) and includes motion recipes from [transitions.dev](https://github.com/Jakubantalik/transitions.dev). See [`ClientApp/README.md`](ClientApp/README.md#credits) and [`ClientApp/THIRD_PARTY_NOTICES.md`](ClientApp/THIRD_PARTY_NOTICES.md) for attribution and retained license notices.

