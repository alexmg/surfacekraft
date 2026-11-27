---
title: Migrate Code Analyzer Playground Mode from roslyn-codelens-mcp to Glider MCP
status: done
created: 2026-11-27
summary: Replace roslyn-codelens-mcp and its .config/dotnet-tools.json manifest with Glider (dotnet tool exec "glider@*"), adopt generic code-analyzer naming across the UI, catalog (code-analyzer/v1), macros, options, endpoints, and tests so future MCP server swaps stay isolated to GliderMcpService, redesign the 6 showcase scenarios and hybrid 7-macro catalog around Glider's verified capabilities, and simplify the workspace switcher for Glider's single-solution lifecycle.
---

# Migrate Code Analyzer Playground Mode to Glider MCP

When this migration is complete, **A2UI.NET Playground** replaces `roslyn-codelens-mcp` (`2.20.0`, local tool manifest) with **Glider** (`glider@*`, `20.0.0`, executed via `dotnet tool exec` and verified incrementally at build time), adopts generic **`code-analyzer`** naming across the UI, catalog, API routes, service contract, macros, and docs (isolating Glider specifics inside `GliderMcpService` + `VerifyGliderMcpTool`), eliminates workspace-trust gates and unused CodeLens scenarios (`DiBindingCard` / `TestGapActionCard`), and ships **6 high-signal scenarios** backed by a **hybrid set of 7 server macros + 5 custom domain components**.

Because `Glider` reliably computes project graphs, Roslyn complexity, analyzer diagnostics, package version drift, arbitrary `semantic_query` searches, Git diff symbol impact, and unified refactoring diffs (`organize_usings` / `format_document` with `applyChanges: false`), every pre-canned scenario maps cleanly to real tool outputs and deterministic A2UI visual primitives.

---

## Architecture & Data Flow

```mermaid
flowchart LR
  subgraph Browser["ClientApp (Next.js)"]
    UI["Composer &amp; Workspace Switcher<br/>(renders live StaticSurface progress)"]
    CK["CopilotKitProvider<br/>key={catalogId}<br/>playgroundUI | codeAnalyzerUI"]
    RUN["BuildPanel &amp; AgentTap<br/>data:start / data:done / spans"]
    INT["Interactive Actions<br/>SemanticQueryBuilder &amp; Preview buttons"]
    UI --> CK
    CK --> RUN
    CK --> INT
  end

  subgraph Server["A2UI.Playground (.NET 10)"]
    API["/api/catalog &amp; /api/csharp<br/>/api/code-analyzer/workspace* (SSE A2UI ops)"]
    CAT["CatalogService<br/>A2uiGenerator([playground, codeAnalyzer])<br/>Per-catalog MacroExpander &amp; Decompiler"]
    AG["A2uiPlaygroundAgent<br/>(A2uiAguiAgent)"]
    PIPE["A2uiChatClient<br/>&rarr; FunctionInvokingChatClient<br/>&rarr; OpenTelemetry &rarr; IChatClient"]
    MCP["GliderMcpService : ICodeAnalyzerMcpService<br/>Read-only filter + dry-run preview wrappers"]
    OBS["PlaygroundPipelineObserver<br/>&amp; PlaygroundSpanTracker"]

    AG --> PIPE
    AG --> OBS
    AG --> CAT
    PIPE --> MCP
    API --> MCP
    API --> CAT
  end

  subgraph Tool["Tool Runner: dotnet tool exec glider@*"]
    GL["Glider MCP Server v20.0.0<br/>(--solution &lt;path&gt; --no-telemetry)<br/>Verified by incremental MSBuild VerifyGliderMcpTool"]
    WS["MSBuild / Roslyn Workspace<br/>File Watcher + Git Diff + Analyzers"]
    GL --> WS
  end

  CK -- "POST /api/copilotkit/agent/default/run<br/>(forwardedProps: catalogId, format)" --> AG
  INT -- "forwardedProps.copilotkit.ui.action" --> AG
  Browser -- "REST JSON / SSE A2UI ops" --> API
  MCP <-- "JSON-RPC stdio<br/>(ModelContextProtocol SDK)" --> GL
```

---

## Key Design Decisions

| Decision | Choice | Rationale |
| --- | --- | --- |
| **Package acquisition &amp; incremental build check** | Remove `.config/dotnet-tools.json` and `RestoreCodeLensMcpTool`; add `VerifyGliderMcpTool` MSBuild target using `Inputs="$(MSBuildProjectFile)"` + `Outputs="$(IntermediateOutputPath)glider-tool.stamp"` (registered in `FileWrites`) running `dotnet tool exec "glider@*" --no-http-cache --verbosity quiet -- --version` and writing the verified version to the stamp file | Matches [Glider's installation docs](https://glidermcp.com/docs/glider/installation) and prints the installed Glider version on clean/first build or `.csproj` changes. Subsequent incremental builds skip the target completely (`0 ms`, works offline) because `glider-tool.stamp` is newer than `A2UI.Playground.csproj`; `dotnet clean` removes the stamp via `FileWrites`, and `-p:VerifyGliderTool=false` skips it when needed (or `-p:ForceVerifyGliderTool=true` forces re-check). Note: Glider requires .NET 10 SDK+, is free for OSS/non-commercial use, and NuGet packages expire 90 days after release. |
| **Runtime MCP invocation &amp; lifecycle** | Spawn `dotnet tool exec "glider@*" --verbosity quiet -- --solution <defaultSlnx> --no-telemetry` over stdio; expose single active workspace (`load`, `reload`, `unload`, `sync`, `server_status`) | Passing `--solution` warms the default workspace automatically on startup. Unlike `roslyn-codelens-mcp`, Glider manages **one active workspace at a time**, runs `load` synchronously (no `taskId`/`get_task_status` polling), enables a live file watcher (`sync`), and requires **no trust gate** (`trust_solution` / `list_trusted_paths` are removed). |
| **Workspace Switcher &amp; SSE progress** | Stream staged `OperationProgress` via SSE during synchronous `load`/`reload` with local manifest pre-scan + timer heartbeat ticks (`300ms`); replace multi-solution + Trust modal UI with single-workspace **Load / Reload / Unload** + file-watcher status | Preserves the showcase of A2UI reactive `updateDataModel` progress streaming outside chat (`StaticSurface`) even though Glider's `load` call blocks until complete. Step 3 of `OperationProgress` changes from *"Check analyzer trust"* to *"Warm up compilations & watcher"*. |
| **Strict read-only safety + dry-run diff previews** | Filter `McpClient.ListToolsAsync()` against an explicit read-only allowlist (excluding mutating tools and `batch`) **plus** wrap `organize_usings` and `format_document` server-side as read-only preview tools (`applyChanges: false`, `includeDiff: true`) | Glider exposes source-editing tools (`write_file`, `rename_symbol`, `move_type`, `move_member`, `add_member`, `add_type`, `replace_member`, `replace_range`, `consolidate_package_version`, `send_feedback`) that must never reach the LLM, and `batch` could bypass per-tool filtering. Wrapping `organize_usings` and `format_document` (which default `applyChanges` to `true`) in C# `AIFunction` wrappers guarantees the model can never mutate disk state while still producing unified diffs for **DiffPreviewCard**. |
| **Hybrid macro + primitive design** | Keep/update **4** macros (`OperationProgress`, `McpErrorNotice`, `ProjectHealthCard`, `ComplexityHotspot`), drop **2** (`DiBindingCard`, `TestGapActionCard`), add **3** (`PackageDriftCard`, `SemanticQueryBuilder`, `DiffPreviewCard`), keep **5** custom UI components (`SymbolCard`, `DependencyGraph`, `DiagnosticList`, `HierarchyTree`, `ApiDiffList`) | All 6 pre-canned scenarios emit macros for dense domain cards, error recovery, interactive forms, and diff previews while still pairing cleanly with existing `Treemap`, `Heatmap`, `ScatterChart`, `BarChart`, `StatGroup`, and the 5 custom domain components. Macros shrink Express/JSON token length and eliminate brittle multi-node layout drift on repeat cards. |
| **Generic `code-analyzer` naming + Glider adapter** | Rename all public/UI/domain identifiers to **`code-analyzer`** (`code-analyzer` UI choice, `code-analyzer/v1` catalog URI, `CodeAnalyzerCatalog`, `ICodeAnalyzerMcpService`, `CodeAnalyzerMacros`, `CodeAnalyzerOptions` / `CODE_ANALYZER_*` env vars, `/api/code-analyzer/workspace*` routes, `src/a2ui/code-analyzer/`, `code-analyzer-*.json`, `CodeAnalyzerPlaygroundTests.cs`), while keeping **`GliderMcpService`** and **`VerifyGliderMcpTool`** for the Glider-specific implementation | Decouples A2UI catalogs, frontend renderers, macros, routes, options, and tests from any single MCP server vendor. Replacing the MCP server again in the future only touches `GliderMcpService` and the MSBuild target instead of churning UI/catalog/API contracts. |

---

## Six Showcase Scenarios Mapped to Glider Tools &amp; A2UI

| # | Scenario | Glider Tools Used | Primary A2UI Composition (Macros + Charts + Domain Components) |
| --- | --- | --- | --- |
| **1** | **Codebase Health &amp; Project Footprint** | `server_status(includeProjects: true)`, `analyze_complexity`, `find_unused_symbols`, `diagnostic_hotspots`, `find_package_consolidation_candidates` | `Heading` + `StatGroup` + `Treemap` (projects sized by LoC, type count, or method count) + `ScatterChart` (complexity vs LoC per type/method) + grid of `ProjectHealthCard` macros |
| **2** | **Diagnostic Matrix &amp; Hotspots** | `diagnostic_hotspots(groupBy: "project" / "id")`, `get_diagnostics(includeAnalyzers: true)` | `Heading` + `StatGroup` (errors / warnings / info / analyzer totals) + `Heatmap` (project × severity or diagnostic category/rule prefix) + `DiagnosticList` (filterable rule list with file:line) |
| **3** | **Package Version Drift &amp; Unused Refs** | `find_package_consolidation_candidates`, `find_package_usages`, `find_unused_project_references` | `Heading` + `StatGroup` + `BarChart` (version spread or unused ref counts by project) + `PackageDriftCard` macros (with action button to inspect usages) + `DataTable` for unused project references |
| **4** | **Semantic Query Builder + Safe Diff Preview** | `server_status(includeProjects: true)`, `semantic_query`, `diagnostic_hotspots(idPrefix: "CS8019")` (optional target discovery), `organize_usings` (safe preview wrapper), `format_document` (safe preview wrapper) | **Turn 1 (Form or Targeted Query):** `SemanticQueryBuilder` macro (project selector, symbol kinds, modifiers, name glob, attribute/parameter filters, `"Run semantic query"` action) or direct candidate list (`DataTable` / `SymbolCard`).<br/>**Turn 2 (Interactive Submit / Preview):** `DataTable` or `SymbolCard` results with per-file preview action, plus `DiffPreviewCard` macro (`Card` + file/operation header + `"Dry-run preview"` `Badge` + unified `CodeBlock(language: "diff")`) |
| **5** | **Async / CancellationToken Audit &amp; Complexity Hotspots** | `semantic_query(kinds: "Method", modifiers: "async", mustNotHaveParameterType: "CancellationToken")`, `analyze_complexity(sortBy: "complexity", sortOrder: "desc")` | `Heading` + `StatGroup` + `BarChart` (top methods by cyclomatic complexity) + grid of `ComplexityHotspot` macros + `DataTable` of async methods missing `CancellationToken` |
| **6** | **Architecture, Type Hierarchy &amp; Git Change Impact** | `get_project_graph(includeEdges: true, includeCycles: true)`, `find_code` / `get_type_hierarchy` / `get_type_dependencies`, `changed_symbols`, `analyze_change_impact` | `Heading` + `DependencyGraph` + `HierarchyTree` / `SymbolCard` (for inspected type) + `ApiDiffList` (git changed declarations &amp; transitive callers/implementations impact) |

> **Why Scenario 4 works reliably in two ways:**
> 1. **Guided Interactive Flow:** Asking *"Open a semantic query builder to find symbols and preview cleanup diffs"* pre-populates project options from `server_status` and renders `SemanticQueryBuilder` + quick file candidates from `diagnostic_hotspots(idPrefix: "CS8019")`; clicking **Run semantic query** submits the `@path` form payload via CopilotKit `forwardedProps.copilotkit.ui.action` back to `A2uiPlaygroundAgent`, which invokes `semantic_query` and renders matching files with **Preview organize usings** / **Preview format** actions feeding `DiffPreviewCard`.
> 2. **One-Shot Target Discovery:** Asking *"Find a file with unused usings (`CS8019`) or formatting drift and preview `organize_usings` without applying changes"* skips the form and previews the diff immediately via `DiffPreviewCard`.

---

## Hybrid Macro &amp; Component Contracts

All 7 server macros live in `CodeAnalyzerMacros.cs` (`samples/A2UI.Playground`) and are mirrored in `ClientApp/src/a2ui/code-analyzer/macros.ts` for schema export (`code-analyzer-inference-catalog.json`).

### 1. Kept &amp; Updated Macros (4)

| Macro | Updated Props &amp; Behavior | Expansion Primitives |
| --- | --- | --- |
| `OperationProgress` | Keep `(title, subtitle?, status, tone?, percent, phase?, elapsed?, details?, steps?)`. Remove `"untrusted"` matching from `statusColor`; keep `ready/succeeded/done/healthy/pass` &rarr; `success`, `fail/error/critical` &rarr; `danger`, `warn/loading/running/indexing` &rarr; `warning`. | `Card`, `Row`, `Column`, `Icon("cpu")`, `Title`, `Caption`, `Badge`, `Progress`, `KeyValueList`, `Timeline` |
| `McpErrorNotice` | Keep `(code, title, message, solution?, hint?, actionLabel?, onAction?)`. Update error codes to workspace reality (`NoSolutionLoaded`, `WorkspaceLoading`, `SymbolNotFound`, `AmbiguousSymbol`, `FileNotFound`, `OperationTimeout`). Drop `SolutionNotTrusted` branching (`tone` defaults to `warning` for `NoSolutionLoaded`/`WorkspaceLoading`, `error` otherwise). | `Card`, `Alert`, `KeyValueList`, `Row`, `Button` |
| `ProjectHealthCard` | Replace the 7 old `get_project_health` parameters with Glider-backed metrics:<br/>`project` (req), `status?`, `tone?`, `complexityHotspots` (req, number), `maxComplexity?` (number), `unusedSymbols` (req, number), `unusedParameters?` (number), `warningsCount` (req, number), `errorsCount?` (number), `linesOfCode?` (number), `packageDrift?` (number), `topHotspot?` (string). | `Card`, header `Row` + `Icon("folder-git-2")` + `Title` + `Badge`, `KeyValueList(columns: 2)` omitting unset optional fields, optional `Caption("Top hotspot: ...")` |
| `ComplexityHotspot` | Align metrics with `analyze_complexity`:<br/>`symbol` (req), `signature?`, `project?`, `file?`, `line?`, `cyclomatic` (req), `linesOfCode?` (replaces `cognitive`), `methodCount?` (or `parameterCount?`), `severity?` (`low \| moderate \| high \| critical`), `recommendation?`. (Avoid inventing metrics Glider doesn't compute like cognitive complexity or nesting depth.) | `Card`, header `Row` + `Title` + location `Caption`, severity `Badge`, `Text` signature, `KeyValueList(columns: 3)`, `Caption` recommendation |

### 2. Dropped Macros (2)

- **Remove `DiBindingCard`:** Glider has no dedicated `get_di_registrations` equivalent (DI discovery would require ad-hoc `semantic_query` heuristics that do not justify a specialized macro).
- **Remove `TestGapActionCard`:** Glider has no `find_uncovered_symbols` / `generate_test_skeleton` tools. Replace test-gap prompts with Async/`CancellationToken` auditing + Complexity hotspots.

### 3. New Macros (3)

| Macro | Parameters | Expansion &amp; Notes |
| --- | --- | --- |
| `PackageDriftCard` | `packageId` (req), `versions` (`string[]`, req), `projectCount` (req), `recommendedVersion?` (string), `hasAuditFinding?` (bool), `auditSummary?` (string), `severity?` (`low \| moderate \| high \| critical`), `actionLabel?` (string), `onAction?` (action) | Expands to `Card` &rarr; header `Row` (`Icon("package")`, `Title(packageId)`, drift/audit `Badge`) + `KeyValueList` (Projects affected, Detected versions CSV, Target version) + optional warning `Alert` / `Caption` when `hasAuditFinding` is true + optional `Button` (`onClick: onAction`) to drill down via `find_package_usages`. |
| `SemanticQueryBuilder` | `title?` (default `"Semantic query builder"`), `description?`, `projects?` (`string[]` from `server_status`), `basePath?` (default `"/query"`), `actionName?` (default `"run_semantic_query"`), `submitLabel?` (default `"Run semantic query"`), `onAction?` (optional explicit action) | Expands into a `Card` containing:<br/>- `Column` header (`Title`, optional `Text` description)<br/>- `Row` / `Grid`: `Select` for **Project** (populated from `projects` + `"All projects"`, bound to `{ "@path": $"{basePath}/project" }`) and `Select` for **Symbol Kind** (`Method`, `Class`, `Interface`, `Record`, `Struct`, `Property`, bound to `{ "@path": $"{basePath}/kinds" }`)<br/>- `Row` / `Grid`: `TextField` for **Modifiers** (e.g. `async`, `public,static`, bound to `{ "@path": $"{basePath}/modifiers" }`) and `TextField` for **Name Pattern** (glob e.g. `*Service*`, bound to `{ "@path": $"{basePath}/namePattern" }`)<br/>- `Row` / `Grid`: `TextField` for **Must Have Attribute** (`{ "@path": $"{basePath}/mustHaveAttribute" }`) and `TextField` for **Must Not Have Param Type** (`{ "@path": $"{basePath}/mustNotHaveParameterType" }`)<br/>- `CheckBox` for **Include External Metadata** (`{ "@path": $"{basePath}/includeExternal" }`)<br/>- Right-aligned `Button` (`variant: "primary"`, `onClick: onAction ?? { event: { name: actionName, context: { project, kinds, modifiers, namePattern, mustHaveAttribute, mustNotHaveParameterType, includeExternal } } }` bound to `{ "@path": $"{basePath}/*" }`). |
| `DiffPreviewCard` | `filePath` (req), `operation` (req: e.g. `"organize_usings"` / `"format_document"`), `project?` (string), `diff` (req: unified diff string), `hasChanges?` (bool, default `true`), `summary?` (string), `hunkCount?` (number) | Expands to `Card` &rarr; header `Row` (`Icon("file-diff")`, `Title(basename or filePath)`, `Caption(operation + project)`, `Badge("Preview only (not applied)", color: "info", variant: "soft")`) + optional `Alert("No changes needed", tone: "success")` when `hasChanges == false` + optional `Text(summary)` + `CodeBlock(code: diff, language: "diff", filename: filePath)`.<br/>*Confirmed:* Enhance `CodeBlock` in `ClientApp/src/a2ui/catalog/renderers/content.tsx` so `language === "diff"` renders colored `+`, `-`, and `@@` diff lines cleanly instead of JS token highlighting (`sugar-high`). |

### 4. Custom UI Components Kept (5)

Keep `SymbolCard`, `DependencyGraph`, `DiagnosticList`, `HierarchyTree`, and `ApiDiffList` unchanged structurally in `definitions.ts` and `renderers.tsx`, updating only JSDoc/description comments to reference static-analysis MCP capabilities (`find_code`, `semantic_query`, `get_project_graph`, `get_diagnostics`, `get_type_hierarchy`, `changed_symbols`, `analyze_change_impact`).

---

## Phased Implementation Steps

### Phase 1: Incremental MSBuild Verification &amp; Glider Backend Adapter
- [x] Delete `.config/dotnet-tools.json`.
- [x] Update [A2UI.Playground.csproj](samples/A2UI.Playground/A2UI.Playground.csproj): replace `RestoreCodeLensMcpTool` target with incremental `VerifyGliderMcpTool`:
  - `BeforeTargets="Build"`, `Condition="'$(VerifyGliderTool)' != 'false' And ('$(ForceVerifyGliderTool)' == 'true' Or !Exists('$(IntermediateOutputPath)glider-tool.stamp'))"` (plus `Inputs="$(MSBuildProjectFile)"` + `Outputs="$(IntermediateOutputPath)glider-tool.stamp"`).
  - Run `dotnet tool exec "glider@*" --no-http-cache --verbosity quiet -- --version`, capture trimmed stdout, print `Glider MCP tool version: ...` via `<Message Importance="High" ... />`, write `$(_GliderVersion)` to `$(IntermediateOutputPath)glider-tool.stamp` via `<WriteLinesToFile ... />`, and register the stamp in `<FileWrites>` so `dotnet clean` removes it while repeated builds skip it (`0 ms`). Keep `ModelContextProtocol` (`2.4.0`) package reference.
- [x] Update [PlaygroundOptions.cs](samples/A2UI.Playground/PlaygroundOptions.cs): replace `CodeLensOptions` with `CodeAnalyzerOptions` (`Enabled`, `McpCommand`, `SolutionPath`, `CatalogPath`, `NoWatch`), reading `CODE_ANALYZER_ENABLED`, `CODE_ANALYZER_MCP_COMMAND`, `CODE_ANALYZER_SOLUTION_PATH`, `CODE_ANALYZER_CATALOG_PATH`, `CODE_ANALYZER_NO_WATCH`.
- [x] Replace `IRoslynCodeLensService.cs` and `RoslynCodeLensMcpService.cs` with `ICodeAnalyzerMcpService.cs` and `GliderMcpService.cs`:
  - Launch `dotnet tool exec "glider@*" --verbosity quiet -- --solution "<defaultPath>" --no-telemetry` (plus `--no-watch` if configured, or `CODE_ANALYZER_MCP_COMMAND` override) via `StdioClientTransport`, retaining `ActivitySource("A2UI.Playground.Mcp")` spans and lazy auto-reconnect.
  - Replace multi-solution + trust records (`CodeLensSolutionInfo`, `CodeLensTaskStartResult`, `TrustCalls`) with generic single-workspace models: `CodeAnalyzerConnectionStatus`, `CodeAnalyzerWorkspaceState` (`Status`, `StatusMessage`, `DefaultSolutionPath`, `ActiveWorkspace: CodeAnalyzerWorkspaceInfo?`, `FileWatcherStatus`, `LicenseInfo?`), `CodeAnalyzerWorkspaceInfo` (`Name`, `Path`, `ProjectCount`, `Projects`, `SdkStyleCount`, `LegacyCount`), `CodeAnalyzerOperationResult`.
  - Retain `ScanSolutionManifest(string path)` (0 ms `.sln`/`.slnx` project parser) for instant initial `OperationProgress` step counts during load/reload.
  - Filter `McpClient.ListToolsAsync()` strictly against `GliderMcpService.ReadOnlyLlmToolAllowlist` (see Appendix) so no edit, refactor, package-mutation, feedback, lifecycle, or `batch` tools reach the LLM.
  - Wrap `organize_usings` and `format_document` in read-only `AIFunction` wrappers (`ReadOnlyDiffPreviewFunction`) that strip/override `applyChanges` to `false` and force `includeDiff: true` before delegating to the underlying `McpClientTool`.

### Phase 2: Backend Macros, Multi-Catalog Service, Endpoints &amp; Agent Prompts
- [x] Replace [CodeLensMacros.cs](samples/A2UI.Playground/CodeLensMacros.cs) with `CodeAnalyzerMacros.cs` implementing all **7** macros (`OperationProgress`, `McpErrorNotice`, `ProjectHealthCard`, `ComplexityHotspot`, `PackageDriftCard`, `SemanticQueryBuilder`, `DiffPreviewCard`), handling both literal props and `@path` bindings consistently with [PlaygroundMacros.cs](samples/A2UI.Playground/PlaygroundMacros.cs).
- [x] Update [CatalogService.cs](samples/A2UI.Playground/CatalogService.cs):
  - Load `code-analyzer-inference-catalog.json` (`https://a2ui-dotnet.dev/a2ui/catalogs/code-analyzer/v1`, C# class `CodeAnalyzerCatalog`, property `CodeAnalyzer`) alongside `inference-catalog.json` (`playground/v1`).
  - Wire `CodeAnalyzerMacros.All` and `CodeAnalyzerMacros.ExpandedMacroNames`, update `ResolveProfile` / `BuildOperationProgressSurface` (changing *"Check analyzer trust"* step text to *"Warm up compilations &amp; watcher"*).
- [x] Update [A2uiPlaygroundAgent.cs](samples/A2UI.Playground/A2uiPlaygroundAgent.cs):
  - Inject `ICodeAnalyzerMcpService`, attach `analyzerService.AnalysisTools` when the `code-analyzer/v1` catalog is active, and rewrite `BuildSystemPrompt` for Glider's tools, `symbolKey` workflow (`find_code`/`semantic_query` &rarr; `analyze_change_impact`/`get_type_hierarchy`/`find_callers`), `SemanticQueryBuilder` form actions, and read-only diff preview rules (`organize_usings` / `format_document` are read-only previews).
- [x] Update [PlaygroundPipelineObserver.cs](samples/A2UI.Playground/PlaygroundPipelineObserver.cs):
  - Reference `CatalogService.CodeAnalyzerCatalogId` and `CodeAnalyzerMacros.ExpandedMacroNames`, update `EmitPreCompositionProgress` label (`"Code Analyzer v1"`, `"Code Analyzer MCP"`).
- [x] Update [Program.cs](samples/A2UI.Playground/Program.cs):
  - Register `GliderMcpService` as `ICodeAnalyzerMcpService` + `IHostedService`.
  - Replace `/api/codelens/solutions*` with simplified generic workspace endpoints (`/api/code-analyzer/workspace*`):
    - `GET /api/code-analyzer/workspace` &rarr; calls `server_status(includeProjects: true)` + returns `CodeAnalyzerWorkspaceState`.
    - `POST /api/code-analyzer/workspace/load` (`{ path, includeProjects? }`) &rarr; validates existing `.sln`/`.slnx`/`.csproj`, streams SSE `OperationProgress` (`Scan manifest` &rarr; `Load workspace` while running synchronous `load` alongside a `300ms` periodic heartbeat updating elapsed time &rarr; `Verify watcher &amp; status` via `server_status` &rarr; `100% ready` + `result`).
    - `POST /api/code-analyzer/workspace/reload` (`{ includeProjects? }`) &rarr; streams SSE `OperationProgress` around synchronous `reload`.
    - `POST /api/code-analyzer/workspace/unload` &rarr; calls `unload` and returns updated `CodeAnalyzerWorkspaceState`.
    - *(Remove `/active` and `/trust` endpoints.)*

### Phase 3: Frontend `code-analyzer/v1` Catalog, Workspace Switcher, Prompts &amp; Docs
- [x] Rename `ClientApp/src/a2ui/codelens/` to `ClientApp/src/a2ui/code-analyzer/` (`ids.ts` with `CODE_ANALYZER_CATALOG_ID = "https://a2ui-dotnet.dev/a2ui/catalogs/code-analyzer/v1"`, `definitions.ts`, `renderers.tsx`, `macros.ts`, `samples.ts`, `instructions.ts`).
  - Implement TypeScript definitions &amp; samples for the 7 macros in `code-analyzer/macros.ts` &amp; `code-analyzer/samples.ts`.
  - Update `code-analyzer/instructions.ts` with `CODE_ANALYZER_DESIGN_RULES` (matching Glider parameter nuances and hybrid macro + visualization selection).
  - Add unified diff line styling when `language === "diff"` inside `CodeBlock` in [content.tsx](samples/A2UI.Playground/ClientApp/src/a2ui/catalog/renderers/content.tsx) so `DiffPreviewCard` clearly highlights `-`, `+`, and `@@` hunks.
- [x] Update [export-catalog.ts](samples/A2UI.Playground/ClientApp/scripts/export-catalog.ts) to generate `src/a2ui/export/code-analyzer-catalog.json` and `src/a2ui/export/code-analyzer-inference-catalog.json` (removing stale `codelens-*.json` exports), and run `pnpm catalog:export`.
- [x] Update catalog wiring &amp; components across ClientApp:
  - [providers.tsx](samples/A2UI.Playground/ClientApp/src/components/app/providers.tsx): `CatalogChoiceId = "playground" | "code-analyzer"`.
  - [catalog-switcher.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/catalog-switcher.tsx), [composer.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/composer.tsx), [workbench.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/workbench.tsx), [catalog-drawer.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/catalog-drawer.tsx), [static-surface.tsx](samples/A2UI.Playground/ClientApp/src/components/app/static-surface.tsx), [csharp-tab.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/csharp-tab.tsx), [run-store.ts](samples/A2UI.Playground/ClientApp/src/lib/run-store.ts).
  - UI labels: `"Code Analyzer"` / `"Code Analyzer (.NET)"` (with subtle Glider Roslyn MCP indicator inside the switcher/drawer).
- [x] Refactor [solution-switcher.tsx](samples/A2UI.Playground/ClientApp/src/components/playground/solution-switcher.tsx) (renaming cleanly to `workspace-switcher.tsx`):
  - Show active workspace name/path, loaded project count, file-watcher badge, **Reload** button (`POST /api/code-analyzer/workspace/reload`), **Unload** button (`POST /api/code-analyzer/workspace/unload`), and **Load `.sln`/`.slnx`/`.csproj`** form (`POST /api/code-analyzer/workspace/load` with optional `includeProjects` comma list) rendering streamed SSE `OperationProgress` inside `StaticSurface`.
  - Remove loaded-solutions switcher list and Trust Confirmation modal (`ShieldAlert` / `Trust analyzers`).
- [x] Update [example-prompts.ts](samples/A2UI.Playground/ClientApp/src/lib/example-prompts.ts) category `"Roslyn CodeLens (.NET)"` &rarr; `"Code Analyzer (.NET)"` with the **6 new scenario prompts** (see Appendix).
- [x] Update docs pages (`src/components/docs/{catalog-index.ts,docs-sidebar.tsx,tile-sizes.ts,source.ts}`, `src/a2ui/catalog/samples/index.ts`, `src/components/site/site-header.tsx`, `src/app/components/page.tsx`, `src/app/components/macros/page.tsx`) so `/components` and `/components/macros` render live previews of the updated custom components and 7 Code Analyzer macros.

### Phase 4: Tests &amp; Documentation
- [x] Replace/update `tests/A2uiPlayground.Sample.Tests/CodeLensPlaygroundTests.cs` (rename to `CodeAnalyzerPlaygroundTests.cs`) and update `CODELENS_ENABLED` refs in [PlaygroundBackendTests.cs](tests/A2uiPlayground.Sample.Tests/PlaygroundBackendTests.cs) &amp; [ServiceDefaultsTelemetryTests.cs](tests/A2uiPlayground.Sample.Tests/ServiceDefaultsTelemetryTests.cs) to `CODE_ANALYZER_ENABLED`:
  - Multi-catalog `/api/catalog` &amp; `A2uiGenerator` switching (`code-analyzer/v1`).
  - `CodeAnalyzerMacros` expansion &amp; Express round-trip tests for all 7 macros (including `PackageDriftCard`, `SemanticQueryBuilder` form bindings + default `onClick` action, `DiffPreviewCard`, updated `ProjectHealthCard` / `ComplexityHotspot`).
  - Read-only tool filtering test: verify `ReadOnlyLlmToolAllowlist` excludes all mutating/lifecycle tools (`write_file`, `rename_symbol`, `move_type`, `move_member`, `add_member`, `add_type`, `replace_member`, `replace_range`, `consolidate_package_version`, `send_feedback`, `load`, `reload`, `unload`, `sync`, `batch`) and verifies safe preview wrapper forces `applyChanges = false`, `includeDiff = true` even if arguments pass `applyChanges = true`.
  - `/api/code-analyzer/workspace*` integration tests with `FakeCodeAnalyzerMcpService`: `GET /workspace`, `POST /workspace/load` SSE `OperationProgress` stream, `POST /workspace/reload`, `POST /workspace/unload`.
  - `FunctionInvokingChatClient` &rarr; `A2uiChatClient` &rarr; `a2ui.pipeline` (`data:start`/`data:done`/`macro`) end-to-end test using `FakeStreamingChatClient` with a Code Analyzer scenario surface.
- [x] Update [README.md](README.md) and [samples/A2UI.Playground/README.md](samples/A2UI.Playground/README.md): document the **Code Analyzer (.NET)** mode powered by Glider (`glider@*` via `dotnet tool exec`), incremental MSBuild `VerifyGliderMcpTool` check (and Glider's .NET 10 SDK / OSS license / 90-day package expiry notes), single-workspace switching/reloading, the 7 macros, and the 6 scenario prompts.

---

## Verification Plan

1. **Build-time Glider verification, incremental skip check &amp; .NET test suite:**
   ```powershell
   dotnet test a2ui-agent-dotnet.slnx
   ```
   Expect: `VerifyGliderMcpTool` runs `dotnet tool exec "glider@*" --no-http-cache --verbosity quiet -- --version` on clean build, logs the Glider version, writes `$(IntermediateOutputPath)glider-tool.stamp`, and skips on a second immediate `dotnet build` (`0 ms`); all tests across `A2UI.*` and `A2uiPlayground.Sample.Tests` pass with 0 failures.
2. **Frontend catalog export, TypeScript &amp; static bundle:**
   ```powershell
   pnpm --dir samples/A2UI.Playground/ClientApp catalog:export
   pnpm --dir samples/A2UI.Playground/ClientApp typecheck
   pnpm --dir samples/A2UI.Playground/ClientApp build:static
   ```
   Expect: `code-analyzer-catalog.json` and `code-analyzer-inference-catalog.json` emit cleanly with 7 macros and 5 domain components; `tsc --noEmit` reports 0 errors; `next build` static export succeeds (including `/components` and `/components/macros`).
3. **End-to-end live verification (when `OPENAI_*` configured):**
   - Start `A2UI.Playground` and confirm **Code Analyzer (.NET)** mode shows `a2ui-agent-dotnet.slnx` (14 projects) and active file watcher without any trust modal.
   - Trigger **Reload** in the Workspace switcher &rarr; verify inline `OperationProgress` `StaticSurface` streams live ticks to 100% ready.
   - Smoke-test all **6 prompts**, verifying Run-tab tool spans and rendered surfaces:
     1. Health + `Treemap` + `ScatterChart` + `ProjectHealthCard`s
     2. Diagnostic `Heatmap` + `DiagnosticList`
     3. `PackageDriftCard`s + `BarChart` + `DataTable`
     4. `SemanticQueryBuilder` form submit &rarr; `DiffPreviewCard` dry-run unified diff (confirm workspace files remain untouched in `git status`)
     5. Async/`CancellationToken` `DataTable` + `ComplexityHotspot`s + `BarChart`
     6. `DependencyGraph` + `HierarchyTree` + `ApiDiffList`

---

<details>
<summary>Appendix: Glider Read-Only Allowlist, Parameter Rules &amp; 6 Scenario Prompts</summary>

### Read-Only LLM Tool Allowlist (`GliderMcpService.ReadOnlyLlmToolAllowlist`)

**Directly exposed read-only Glider tools (31):**
- **Discovery &amp; Source:** `find_code`, `semantic_query`, `search_text`, `get_structure`, `get_symbol_at_position`, `get_symbol_info`, `get_type_info`, `get_source`, `get_file_contents`, `view_external_definition`
- **Relationships &amp; Hierarchy:** `find_references`, `find_callers`, `get_outgoing_calls`, `find_implementations`, `find_overrides`, `get_type_hierarchy`, `get_type_dependencies`
- **Architecture, Packages &amp; Workspace:** `get_project_graph`, `get_project_format_summary`, `server_status`, `find_package_usages`, `find_package_consolidation_candidates`, `find_unused_project_references`, `find_external_dependency_usages`
- **Health, Complexity, Diagnostics &amp; Git Impact:** `analyze_complexity`, `get_diagnostics`, `diagnostic_hotspots`, `find_unused_symbols`, `find_unused_parameters`, `changed_symbols`, `analyze_change_impact`

> **Important Security Note on `batch`:** Because Glider's `batch` tool executes sub-operations server-side inside `glider` (bypassing `FunctionInvokingChatClient`'s per-tool filter), **exclude `batch` from `ReadOnlyLlmToolAllowlist`** so the LLM can never tunnel mutating tools inside a batch call.

**Server-enforced read-only dry-run wrappers (2):**
- `organize_usings` (wrapped `AIFunction`: overrides `applyChanges = false`, `includeDiff = true`)
- `format_document` (wrapped `AIFunction`: overrides `applyChanges = false`, `includeDiff = true`)

**Excluded tools (handled only by REST endpoints or forbidden):**
- **Workspace lifecycle (REST-only):** `load`, `reload`, `unload`, `sync`
- **Mutating &amp; feedback (excluded completely):** `write_file`, `rename_symbol`, `move_type`, `move_member`, `add_member`, `add_type`, `replace_member`, `replace_range`, `consolidate_package_version`, `send_feedback`, `batch`

### Verified Glider Schema Rules (for System Prompt &amp; `instructions.ts`)
- **Opaque `symbolKey` workflow:** `get_symbol_info`, `get_source`, `find_references`, `find_callers`, `get_outgoing_calls`, `find_implementations`, `find_overrides`, `get_type_hierarchy`, and `analyze_change_impact` all require an opaque `symbolKey` obtained from `find_code`, `semantic_query`, `get_structure`, or `get_symbol_at_position`. Never pass raw symbol names as `symbolKey`.
- **`find_code`:** Uses `query` (supports `*` and `?` globs, not regex) and optional `kinds` CSV (e.g., `"Class,Method"`).
- **`semantic_query`:** Accepts `kinds`, `modifiers`, `namePattern`, `returnType`, `mustHaveAttribute`, `mustNotHaveAttribute`, `mustHaveParameterType`, `mustNotHaveParameterType`, and `scope` object (`{ "mode": "solution" | "project" | "document" | "pathPrefix", "projectName"?, "filePath"?, "pathPrefix"? }`).
- **`changed_symbols`:** Takes `git: { mode: "branch" | "direct" | "worktree" | "staged" | "unstaged", baseRef?, headRef?, includeUntracked? }`.
- **Dry-run previews:** `organize_usings` and `format_document` accept `{ filePath, projectName?, maxDiffChars? }` and always execute in preview-only mode (`applyChanges: false`, `includeDiff: true`); present results with `DiffPreviewCard` and never claim files were modified on disk.

### 6 Starter Prompts for `"Code Analyzer (.NET)"`
1. **Codebase Health &amp; Footprint:** `"Give me a codebase health dashboard across all projects: complexity hotspots, unused symbols, analyzer warnings, and a Treemap of project size plus a complexity vs lines-of-code scatter chart"`
2. **Diagnostic Matrix &amp; Hotspots:** `"Analyze compiler and analyzer diagnostics across the solution, show a project-by-severity or rule Heatmap, KPI stats, and the top diagnostic findings"`
3. **Package Drift &amp; Unused Refs:** `"Audit NuGet package version drift across projects, list consolidation candidates with PackageDriftCard, and check for unused project references"`
4. **Semantic Query Builder + Diff Preview:** `"Open a SemanticQueryBuilder preloaded with the solution's projects so I can search symbols, and also preview a dry-run organize_usings or format_document diff on a file with diagnostics"`
5. **Async CancellationToken Audit &amp; Hotspots:** `"Find async methods missing a CancellationToken parameter alongside the top cyclomatic complexity hotspots, ranked with ComplexityHotspot cards and a chart"`
6. **Architecture &amp; Git Change Impact:** `"Show the solution project dependency graph, check for cycles, inspect A2uiChatClient's hierarchy, and analyze Git worktree changed symbols and their change impact"`

</details>
