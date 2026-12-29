# ASP.NET Core Hosting: AG-UI & CopilotKit

**Surfacekraft** includes four ASP.NET Core hosting libraries built on `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore`:

- **`Surfacekraft.A2ui.Hosting.AgUi`:** Streams A2UI 1.0 surfaces progressively over the [AG-UI protocol](https://docs.ag-ui.com/) using `ACTIVITY_SNAPSHOT` and RFC 6902 `ACTIVITY_DELTA` JSON Patch events, manages multi-turn surface updates, supports per-thread run cancellation, and exposes `/api/express` JSON-to-Express decompilation.
- **`Surfacekraft.A2ui.Hosting.CopilotKit`:** Layers **CopilotKit Runtime v2** companion endpoints (`/info`, `/agent/{agentId}/connect`, `/agent/{agentId}/stop/{threadId}`) and `generative-ui-surface` envelope conventions on top of `Surfacekraft.A2ui.Hosting.AgUi`.
- **`Surfacekraft.IntelligentUi.Hosting.AgUi`:** Hosts sandboxed Open Intelligent UI widgets and 4-rail presentation routing (`Text`, `A2UI`, `Intelligent UI`, `MCP Apps`) over AG-UI. See [Open Intelligent UI](./intelligent-ui.md).
- **`Surfacekraft.McpApps.Hosting.AgUi`:** Bridges SEP-1865 `ui://` MCP Apps into AG-UI with mediated `/resource`, `/tools/call`, `/resources/read`, and `/context` host endpoints. See [MCP Apps](./mcp-apps.md).

---

## How Progressive Surface Streaming Works

When a user sends a prompt to `A2uiAguiAgent`, the server streams UI updates in real time rather than waiting for the entire LLM response to finish:

```mermaid
sequenceDiagram
    participant UI as Browser (AG-UI / CopilotKit)
    participant Host as ASP.NET Core (A2uiAguiAgent)
    participant LLM as IChatClient + A2uiChatClient

    UI->>Host: POST /api/agui/agent/default/run (RunAgentInput)
    Host->>Host: Resolve catalog & inspect history for prior surface
    Host->>LLM: Stream prompt + negotiated A2UI instructions
    LLM-->>Host: First compiled A2UI statement
    Host-->>UI: ACTIVITY_SNAPSHOT (status="streaming", createSurface)
    loop As components & data bindings stream in
        LLM-->>Host: Incremental A2uiMessagesContent
        Host-->>UI: ACTIVITY_DELTA (JSON Patch append to operations array)
    end
    LLM-->>Host: Stream complete
    Host-->>UI: ACTIVITY_DELTA (replace /status -> "ready")
    Host-->>UI: Assistant TextContent (if any)
```

---

## Setting Up `Surfacekraft.A2ui.Hosting.AgUi`

### 1. Register Services & Map the Endpoint

```csharp
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;

var builder = WebApplication.CreateBuilder(args);

// Registers AddAGUIServer() and singleton ActiveRunRegistry
builder.Services.AddA2uiAguiHosting();

builder.Services.AddSingleton(sp =>
{
    var catalogConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
    var generator = new A2uiGenerator([catalogConfig]);
    var options = new A2uiAguiAgentOptions
    {
        Name = "default",
        Description = "A2UI .NET Assistant",
        Catalog = catalogConfig.Catalog,
        ChatClientOptions = new A2uiChatClientOptions
        {
            Generator = generator,
            MaxCompileRetries = 1,
            EnableExpressToDirectJsonFallback = true,
        },
    };

    return new A2uiAguiAgent(
        sp.GetRequiredService<IChatClient>(),
        options,
        sp.GetRequiredService<ActiveRunRegistry>(),
        sp.GetService<ILoggerFactory>());
});

// Optional: register Express decompiler service for /api/express
builder.Services.AddSingleton(_ =>
    new A2uiExpressDecompilerService(BasicCatalog.GetCatalog(A2uiVersion.V10)));

var app = builder.Build();

// IMPORTANT: Add before MapAGUIServer to preserve "role": "activity" messages in multi-turn history
app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");

app.MapAGUIServer(
    "/api/agui/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());

// Optional: POST /api/express ({ "ops": [...] } -> { "express": "...", "renamed": false })
app.MapA2uiExpressEndpoint("/api/express");

app.Run();
```

> [!IMPORTANT]
> Always register `app.UseAguiActivityMessageCompatibility(...)` on your AG-UI run route before `app.MapAGUIServer(...)`. AG-UI clients send prior `ACTIVITY_SNAPSHOT` messages back in conversation history with `"role": "activity"`; the compatibility middleware preserves those snapshots in `RunAgentInput` so `A2uiAguiAgent` can update existing surfaces in place across turns.

---

## Interoperating with Upstream AG-UI Renderers (`OperationsPropertyName`)

Different AG-UI and A2UI JavaScript clients expect different property names inside the `ACTIVITY_SNAPSHOT` `content` envelope:

| Client / Renderer | Expected Activity Type | Expected Operations Key |
|---|---|---|
| Custom AG-UI / A2UI Playground & CopilotKit `generative-ui-surface` | `"a2ui-surface"` / `"generative-ui-surface"` | `"operations"` *(default)* |
| `@ag-ui/a2ui-middleware`, `@ag-ui/a2ui-toolkit`, `@copilotkit/a2ui-renderer` (`a2ui-surface` mode) | `"a2ui-surface"` | `"a2ui_operations"` |

Configure `A2uiSurfaceEnvelopeOptions.OperationsPropertyName` so snapshots (`content[OperationsPropertyName]`), RFC 6902 deltas (`"/a2ui_operations/-"`), and multi-turn history readers all use your frontend's expected key without client-side payload rewriting:

```csharp
var options = new A2uiAguiAgentOptions
{
    Catalog = catalog,
    Envelope = new A2uiSurfaceEnvelopeOptions
    {
        ActivityType = "a2ui-surface",
        OperationsPropertyName = "a2ui_operations",
    },
};
```

---

## Advanced `A2uiAguiAgentOptions` Capabilities

### Dynamic Per-Request Catalogs & Tools

Switch catalogs or attach `AITool` instances (such as MCP tools) per request based on `RunAgentInput.ForwardedProps`:

```csharp
var options = new A2uiAguiAgentOptions
{
    Catalog = defaultCatalog,
    CatalogResolver = runInput =>
        IsAnalyticsMode(runInput) ? analyticsCatalog : defaultCatalog,
    ConfigureChatOptions = (runContext, chatOptions) =>
    {
        if (runContext.Catalog == analyticsCatalog)
        {
            chatOptions.Tools = [.. mcpAnalyticsTools];
        }
    },
};
```

### Pending-Child Skeleton Placeholders

During progressive streaming, a parent `Column` or `Card` may reference child IDs (`["header", "chart", "footer"]`) before `"chart"` and `"footer"` have been emitted by the LLM. Provide `PendingChildPlaceholderFactory` to synthesize lightweight skeleton/placeholder components until the real children arrive:

```csharp
options.PendingChildPlaceholderFactory = missingId => new JsonObject
{
    ["id"] = missingId,
    ["component"] = "Text",
    ["text"] = "Loading…",
    ["variant"] = "caption",
};
```

### Emitting Surfaces Directly from Custom Agents (`A2uiSurfaceEmitter`)

If you write a custom Microsoft Agent Framework `AIAgent` instead of using `A2uiAguiAgent`, you can emit AG-UI surface events directly using `A2uiSurfaceEmitter`:

```csharp
yield return A2uiSurfaceEmitter.CreateSurface("kpi-1", catalog.CatalogId, envelope: envelope);
yield return A2uiSurfaceEmitter.UpsertComponents("kpi-1", flatComponents, envelope: envelope);
yield return A2uiSurfaceEmitter.UpdateDataModel("kpi-1", dataModelJson, path: "/", envelope: envelope);
yield return A2uiSurfaceEmitter.CloseSurface("kpi-1", envelope: envelope);
yield return A2uiSurfaceEmitter.Text("Here are your latest KPIs.");
```

### Run Telemetry & Per-Thread Cancellation

- **`RunObserverFactory` (`IA2uiAguiRunObserver`):** Hook into `OnRunStarted`, `OnLifecycle`, `OnRawTextDelta`, `OnSurfaceSnapshot`, and `OnRunCompleted` to emit custom AG-UI events (`A2uiSurfaceEmitter.CustomEvent(name, payload)`) for live frontend debug drawers.
- **`ActiveRunRegistry`:** Automatically tracks in-flight runs by `threadId` and `runId`. Call `registry.TryStop(threadId, runId)` from a stop endpoint to cancel the underlying LLM request immediately.

---

<a id="copilotkit"></a>

## CopilotKit Integration (`Surfacekraft.A2ui.Hosting.CopilotKit`)

`Surfacekraft.A2ui.Hosting.CopilotKit` configures `A2uiAguiAgent` for **CopilotKit v2** frontends in three lines:

1. `builder.Services.AddA2uiCopilotKitHosting()` registers AG-UI server hosting and `ActiveRunRegistry`.
2. `.UseCopilotKit(...)` configures the `"generative-ui-surface"` activity envelope and resolves prior surfaces from `forwardedProps.copilotkit.ui` (plus edit-intent heuristics).
3. `app.MapCopilotKitRuntimeEndpoints(...)` maps `GET {prefix}/info`, `POST {prefix}/agent/{agentId}/connect`, and `POST {prefix}/agent/{agentId}/stop/{threadId}`.

```csharp
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Hosting.CopilotKit;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddA2uiCopilotKitHosting();

builder.Services.AddSingleton(sp =>
{
    var catalogConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
    var generator = new A2uiGenerator([catalogConfig]);
    var options = new A2uiAguiAgentOptions
    {
        Name = "default",
        Catalog = catalogConfig.Catalog,
        ChatClientOptions = new A2uiChatClientOptions
        {
            Generator = generator,
        },
    }.UseCopilotKit();

    return new A2uiAguiAgent(
        sp.GetRequiredService<IChatClient>(),
        options,
        sp.GetRequiredService<ActiveRunRegistry>(),
        sp.GetService<ILoggerFactory>());
});

var app = builder.Build();

app.UseAguiActivityMessageCompatibility("/api/copilotkit/agent/default/run");

app.MapAGUIServer(
    "/api/copilotkit/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());

app.MapCopilotKitRuntimeEndpoints(rt =>
{
    rt.RoutePrefix = "/api/copilotkit";
    rt.AgentId = "default";
    rt.AgentDescription = "A2UI .NET CopilotKit Agent";
    rt.A2uiEnabled = true;                 // advertises a2uiEnabled + a2ui in /info
    rt.IntelligentUiEnabled = false;       // set true when hosting IntelligentUiWidgetAguiAgent / IntelligentUiAguiAgent
    rt.McpAppsEnabled = false;             // set true when hosting McpAppAguiBridgeAgent + MapMcpAppHostEndpoints
    rt.McpAppsBridgeRoutePrefix = "/api/mcp-apps";
});

app.Run();
```

> [!TIP]
> To host **Intelligent UI** widgets or unified 4-rail (Text + A2UI + Intelligent UI + MCP Apps) routing directly from ASP.NET Core without a Node.js `CopilotRuntime` proxy (wire-compatible with CopilotKit v2), install `Surfacekraft.IntelligentUi.Hosting.AgUi` (and optionally `Surfacekraft.McpApps.Hosting.AgUi`), set `rt.IntelligentUiEnabled = true` / `rt.McpAppsEnabled = true`, and map `app.MapIntelligentUiSandboxEndpoints()` / `app.MapMcpAppHostEndpoints()`. See [Open Intelligent UI](./intelligent-ui.md) and [MCP Apps](./mcp-apps.md).

> [!WARNING]
> `.UseCopilotKit(...)` replaces `options.Envelope` with `CopilotKitSurfaceEnvelope.CreateOptions(...)` (which defaults `OperationsPropertyName` to `"operations"`). If your CopilotKit renderer expects `"a2ui_operations"`, assign `options.Envelope.OperationsPropertyName = "a2ui_operations"` **after** calling `.UseCopilotKit()`.
