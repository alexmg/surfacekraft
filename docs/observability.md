# Observability, Metrics & Error Handling

**Surfacekraft** is built for production observability out of the box using zero-dependency .NET `System.Diagnostics` primitives (`ActivitySource` and `Meter`), source-generated structured `ILogger` messages, and a rich typed exception hierarchy (`A2uiError`).

When no OpenTelemetry listener is attached, tracing and metrics incur near-zero overhead.

---

## Wiring OpenTelemetry Tracing & Metrics

Every Surfacekraft protocol package emits traces and metrics using shared source/meter constants in **`Surfacekraft.Abstractions`** (`SurfacekraftDiagnostics`):

- **A2UI:** `"Surfacekraft.A2ui.AgentSdk"` (`A2uiDiagnostics.ActivitySourceName` / `MeterName`)
- **Open Intelligent UI:** `"Surfacekraft.IntelligentUi"` (`IntelligentUiDiagnostics.ActivitySourceName` / `MeterName`)
- **MCP Apps:** `"Surfacekraft.McpApps"` (`McpAppDiagnostics.ActivitySourceName` / `MeterName`)

Register all three at once in your ASP.NET Core, Worker, or .NET Aspire `ServiceDefaults` setup via `SurfacekraftDiagnostics.AllActivitySourceNames` and `SurfacekraftDiagnostics.AllMeterNames`:

```csharp
using Surfacekraft.Abstractions;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource(SurfacekraftDiagnostics.AllActivitySourceNames))
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddMeter(SurfacekraftDiagnostics.AllMeterNames));
```

---

## Distributed Tracing Spans (`ActivitySource`)

| Span Name | Emitted By | Key Tags (`Activity.Tags`) |
|---|---|---|
| `a2ui.catalog.load` | `CatalogConfig.TransformedCatalog` | `a2ui.catalog.id`, `a2ui.version`, `a2ui.catalog.components_count`, `a2ui.catalog.functions_count`, `a2ui.catalog.transformers_count` |
| `a2ui.processor.create` | `A2uiGenerator.CreateProcessor` | `a2ui.format`, `a2ui.version`, `a2ui.catalog.id`, `a2ui.catalog.count` |
| `a2ui.parse` | `A2uiRequestProcessor.ParseResponse` | `a2ui.format`, `a2ui.version`, `a2ui.catalog.id`, `a2ui.wrapped`, `a2ui.blocks.count`, `a2ui.messages.count` |
| `a2ui.stream` | `A2uiRequestProcessor.OpenStream` | `a2ui.format`, `a2ui.version`, `a2ui.catalog.id`, `a2ui.stream.chunks`, `a2ui.stream.messages`, `a2ui.stream.rejected_blocks` |
| `a2ui.validate` | `A2uiValidator.Validate` | `a2ui.catalog.id`, `a2ui.version`, `a2ui.messages.count`, `a2ui.validation.valid` |
| `a2ui.decompile` | `ExpressDecompiler` | `a2ui.version`, `a2ui.messages.count` |
| `a2ui.macro.expand` | `MacroExpander` | `a2ui.version`, `a2ui.macro.expanded_count` |
| `a2ui.chat` | `A2uiChatClient` | Surface ID, requested/effective format, retry count, fallback usage, and error status |

Whenever an operation fails, `A2uiDiagnostics` marks the span with `ActivityStatusCode.Error` and attaches `a2ui.error.type` and `a2ui.error.code`.

---

## Metrics Reference (`Meter`)

### Core SDK Metrics (`Surfacekraft.A2ui.AgentSdk`)

| Instrument | Type | Unit | Description |
|---|---|---|---|
| `a2ui.parse.duration` | `Histogram<double>` | `ms` | Duration of batch response parsing and compilation (`a2ui.format`, `a2ui.version`, `a2ui.result`). |
| `a2ui.parse.requests` | `Counter<long>` | `{request}` | Count of batch parse operations by format, version, result, and `a2ui.error.code`. |
| `a2ui.stream.duration` | `Histogram<double>` | `ms` | Total duration of a streaming parse session from open to close. |
| `a2ui.stream.messages` | `Counter<long>` | `{message}` | Number of compiled A2UI messages emitted incrementally during streaming. |
| `a2ui.stream.rejected_blocks` | `Counter<long>` | `{block}` | Number of malformed/invalid A2UI blocks rejected during streaming. |
| `a2ui.decompile.duration` | `Histogram<double>` | `ms` | Duration of A2UI JSON-to-Express decompilation. |
| `a2ui.decompile.requests` | `Counter<long>` | `{request}` | Count of Express decompilation operations by version and result. |
| `a2ui.macro.duration` | `Histogram<double>` | `ms` | Duration of server-side macro expansion passes. |
| `a2ui.macro.expansions` | `Counter<long>` | `{expansion}` | Count of expanded macro components by macro name and result. |

### Chat Middleware Metrics (`Surfacekraft.A2ui.Extensions.AI`)

| Instrument | Type | Unit | Description |
|---|---|---|---|
| `a2ui.chat.duration` | `Histogram<double>` | `ms` | End-to-end duration of an `A2uiChatClient` turn including retries and fallback. |
| `a2ui.chat.requests` | `Counter<long>` | `{request}` | Number of chat turns by format, fallback usage, and outcome. |
| `a2ui.chat.retries` | `Counter<long>` | `{retry}` | Number of compile/validation retries triggered by `A2uiChatClient`. |
| `a2ui.chat.fallbacks` | `Counter<long>` | `{fallback}` | Number of automatic Express → DirectJson fallbacks triggered. |

### Open Intelligent UI Metrics (`Surfacekraft.IntelligentUi`)

| Instrument | Type | Unit | Description |
|---|---|---|---|
| `intelligent_ui.routing.duration` | `Histogram<double>` | `ms` | Duration of presentation routing classification (`intelligent_ui.mode`, `intelligent_ui.source`). |
| `intelligent_ui.routing.decisions` | `Counter<long>` | `{decision}` | Count of routing decisions by `mode`, `visualization`, and `source`. |
| `intelligent_ui.widget.duration` | `Histogram<double>` | `ms` | End-to-end widget generation duration by `transport` (`streamed` / `buffered`) and `outcome`. |
| `intelligent_ui.widget.generations` | `Counter<long>` | `{widget}` | Count of generated widgets by `transport` and `outcome`. |
| `intelligent_ui.validation.issues` | `Counter<long>` | `{issue}` | Count of static guardrail findings (`IUI001`–`IUI007`) by `code` and `severity`. |
| `intelligent_ui.widget.retries` | `Counter<long>` | `{retry}` | Count of validation retries triggered by `IntelligentUiChatClient`. |

### MCP Apps Metrics (`Surfacekraft.McpApps`)

| Instrument | Type | Unit | Description |
|---|---|---|---|
| `mcp_apps.resource.load.duration` | `Histogram<double>` | `ms` | Duration of `ui://` resource fetch and validation (`cache`, `delivery`, `outcome`). |
| `mcp_apps.resource.loads` | `Counter<long>` | `{load}` | Count of resource loads by `cache` (`hit`/`miss`), `delivery` (`inline`/`lazy`), and `outcome`. |
| `mcp_apps.validation.issues` | `Counter<long>` | `{issue}` | Count of `McpAppCspBuilder` / URI validation findings (`MCPAPP001`–`MCPAPP005`). |
| `mcp_apps.bridge.requests` | `Counter<long>` | `{request}` | Count of mediated bridge calls by `method` (`tools/call`, `resources/read`, `ui/update-model-context`), `decision` (`allow`/`confirm`/`deny`), `server`, and `tool`. |

### Per-Run & Bridge Observers

Implement `IA2uiAguiRunObserver`, `IIntelligentUiRunObserver` (`Surfacekraft.IntelligentUi.Hosting.AgUi`), or `IMcpAppBridgeObserver` (`Surfacekraft.McpApps.Hosting.AgUi`) to emit custom AG-UI telemetry or audit logs per turn or bridge call. The Playground's `PlaygroundIntelligentUiObserver` turns Intelligent UI validation results and widget completion into `a2ui.pipeline` custom events (`iui:validation`, `iui:widget`) that show up in the Run tab. MCP App bridge decisions are shown in the Run tab from the client side, because the server-side bridge observer cannot write into the AG-UI stream.

---

## Structured Logging (`ILogger`)

Pass an `ILoggerFactory` to `A2uiGenerator`, `CatalogConfig`, `MacroExpander`, `UseA2ui(...)`, or `A2uiAguiAgent` to enable high-performance `[LoggerMessage]` structured logs without boxing or string interpolation overhead when a log level is disabled.

---

## Exception Hierarchy (`Surfacekraft.A2ui.AgentSdk.Exceptions`)

All A2UI-specific exceptions inherit from `A2uiError` (which extends `InvalidOperationException` for seamless .NET compatibility) and expose structured diagnostic context:

- `Code` — Machine-readable error code (e.g., `"VALIDATION_FAILED"`, `"INTEGRITY_ERROR"`, `"UNALLOWED_CHILD"`, `"CATALOG_NOT_FOUND"`).
- `Path` — Normalized JSON Pointer path to the offending field or component.
- `SurfaceId` / `FunctionCallId` — Associated surface or v1.0 RPC call identifier when applicable.
- `Details` — `IReadOnlyList<A2uiErrorDetail>` with per-issue `Path`, `Code`, `Message`, `Line`, and `Column`.

| Exception Type | When Thrown |
|---|---|
| `A2uiParseError` (`A2uiCompilationParseError`) | Malformed JSON, unclosed `<a2ui>` / `<a2ui-json>` tags, or invalid Express DSL syntax (includes `Line`, `Column`, and `HelpMessage` on compilation errors). |
| `A2uiValidationError` (`A2uiCompilationValidationError`) | Schema mismatch, unknown component/property, invalid enum value, or failed dynamic type check. |
| `A2uiIntegrityError` (`SurfaceIdAlreadyExistsError`) | Duplicate component IDs, missing `root` component, dangling child references, cycles, or sub-agent surface ownership conflicts. |
| `A2uiRecursionError` | Component nesting or function call depth exceeds safety bounds. |
| `A2uiCatalogError` | Missing catalog ID, incompatible mixed protocol versions, or failed capability negotiation. |
| `A2uiStateError` / `A2uiDataError` | Invalid `RendererState` transitions or invalid data-model paths/mutations. |
| `A2uiExpressionError` | Invalid function call or check expression structure. |
| `A2uiRpcError` | v1.0 RPC timeout (`RpcErrorCodes.Timeout`), disposed caller, duplicate call ID, or remote execution error. |
