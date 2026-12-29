# MCP Apps

**Packages:** `Surfacekraft.McpApps` · `Surfacekraft.McpApps.Hosting.AgUi`

MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`) support is organized into two layered packages matching Surfacekraft's A2UI layout:

- **`Surfacekraft.McpApps`** (transport-neutral `Microsoft.Extensions.AI` + `ModelContextProtocol`, zero ASP.NET Core, independent of `Surfacekraft.A2ui.*`) — `.UseMcpApps(...)` (`McpAppsChatClient`), turnkey `McpClientAppHostBackend`, `IMcpAppResourceCache`, `IMcpAppModelContextStore`, single-use `IMcpAppConfirmationTokenStore`, `McpAppToolFilter`, `McpAppCspBuilder`, `McpAppBridgePolicy`, and `McpAppDiagnostics`.
- **`Surfacekraft.McpApps.Hosting.AgUi`** (ASP.NET Core AG-UI) — `McpAppAguiBridgeAgent`, `McpAppSurfaceEmitter`, `MapMcpAppHostEndpoints` (`/resource`, `/tools/call`, `/resources/read`, `/context`), `HttpContextMcpAppSessionAccessor`, and `IMcpAppBridgeObserver`.

> [!NOTE]
> Looking for a side-by-side comparison of **A2UI**, **Intelligent UI**, and **MCP Apps**? See [Supported Protocols](./supported-protocols.md).

---

## How MCP Apps Work in Surfacekraft

Unlike Intelligent UI (which uses an LLM presentation router), MCP Apps activate **deterministically** whenever an invoked MCP tool declares a `ui://` resource URI:

1. **Capability advertisement:** `McpAppMetadataReader.CreateClientCapabilities()` advertises `io.modelcontextprotocol/ui` with `mimeTypes: ["text/html;profile=mcp-app"]` on the MCP `ClientCapabilities.Extensions` handshake.
2. **Metadata normalization:** `McpAppMetadataReader.TryReadToolMetadata(...)` reads both modern nested `_meta.ui.resourceUri` (with optional `visibility`: `"model"` / `"app"`) and legacy flat `_meta["ui/resourceUri"]` descriptors without reflection.
3. **Deterministic interception & progressive fallback:** `McpAppToolWrapper` (`DelegatingAIFunction`) wraps any UI-enabled MCP tool:
   - When an AG-UI host wraps its agent in `McpAppAguiBridgeAgent`, invoking the tool fetches and validates the `ui://` resource, registers the invocation in `IMcpAppHostRegistry`, emits `ACTIVITY_SNAPSHOT` (`activityType: "mcp-app"`) with `toolInput`, compiled CSP, permissions, and HTML (or `resourcePending: true` for bundles over `InlineHtmlMaxBytes`), and emits `ACTIVITY_DELTA` once `toolResult` completes.
   - The original text/JSON tool result is always returned untouched to the model, so non-UI hosts (CLIs, background agents) fall back cleanly.
4. **Bidirectional JSON-RPC bridge:** The client renders the app inside `<iframe sandbox="allow-scripts">` (never `allow-same-origin`) and bridges SEP-1865 JSON-RPC 2.0 messages (`ui/initialize`, `ui/notifications/initialized`, `ui/notifications/tool-input`, `ui/notifications/tool-result`, `ui/notifications/size-changed`, `ui/open-link`, `ui/message`, `ui/update-model-context`, `tools/call`, and `resources/read`).

---

## Authoring an MCP Apps Server

Build on `ModelContextProtocol.AspNetCore`, `ModelContextProtocol.Extensions.Apps`, and `McpAppResourceBuilder`:

```csharp
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Surfacekraft.McpApps;

[McpServerToolType]
public sealed class FeatureFlagAppTools
{
    [McpServerTool(Name = "list_flags", ReadOnly = true)]
    [McpAppUi(ResourceUri = "ui://demo/feature-flags.html")]
    public static string ListFlags(string environment = "prod") => /* JSON */;
}

[McpServerResourceType]
public sealed class FeatureFlagAppResources
{
    [McpServerResource(
        UriTemplate = "ui://demo/feature-flags.html",
        Name = "feature-flags",
        MimeType = McpAppConstants.HtmlMimeType)]
    public static TextResourceContents GetConsole()
    {
        var meta = McpAppResourceBuilder.CreateResourceMeta(
            csp: new McpUiResourceCsp(),
            permissions: [],
            prefersBorder: true);
        return McpAppResourceBuilder.CreateHtmlResource(
            "ui://demo/feature-flags.html",
            "<!doctype html>...",
            meta);
    }
}
```

Register `.AddMcpServer().WithHttpTransport().WithTools<FeatureFlagAppTools>().WithResources<FeatureFlagAppResources>().WithMcpApps()` and map `app.MapMcp("/mcp")`. See [`samples/getting-started/08-McpAppsServer`](../samples/getting-started/08-McpAppsServer) for a complete runnable server.

---

## Turnkey Client Backend & Pure `IChatClient` Middleware

Connect one or more `ModelContextProtocol.Client.McpClient` instances with **`McpClientAppHostBackend`** — it automatically discovers `_meta.ui`, filters `visibility: ["app"]` tools away from the LLM via `McpAppToolFilter`, caches `ui://` HTML bundles in `IMcpAppResourceCache`, preserves image/audio/embedded/blob payloads, and wraps UI tools with `McpAppToolWrapper`:

```csharp
using Microsoft.Extensions.AI;
using Surfacekraft.McpApps;

var registry = new InMemoryMcpAppHostRegistry();
var backend = new McpClientAppHostBackend(registry, new McpAppHostOptions());
var modelTools = await backend.RegisterClientAsync("flags", "Feature Flags", mcpClient);

IChatClient chatClient = innerClient
    .AsBuilder()
    .UseMcpApps()
    .UseFunctionInvocation()
    .Build();

await foreach (var update in chatClient.GetStreamingResponseAsync(messages, new ChatOptions { Tools = [.. modelTools] }))
{
    foreach (var item in update.Contents)
    {
        // Typed AIContent items work in console, desktop, Blazor, SignalR, or AG-UI hosts:
        // McpAppToolInputPartialContent -> McpAppLaunchContent -> McpAppResultContent
    }
}
```

`McpClientAppHostBackend` wraps each `McpClient` in a public `McpAppClientSession` (per-request timeouts: 30 s for resource reads, 60 s for tool calls, or `McpAppHostOptions.ClientRequestTimeout` when set). It subscribes to `notifications/resources/list_changed` and drops that server's cached `ui://` bundles, so edited UI resources show up without a restart.

In a generic host, `AddMcpAppClient` registers the backend and connects (and, on shutdown, unregisters) a server at startup:

```csharp
builder.Services.AddMcpAppClient(
    serverId: "flags",
    serverName: "Feature Flags",
    transportFactory: _ => new HttpClientTransport(new() { Endpoint = new Uri("https://flags.example/mcp") }));
```

## Hosting & Mediating MCP Apps over AG-UI

```csharp
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.McpApps;
using Surfacekraft.McpApps.Hosting.AgUi;

builder.Services.AddA2uiAguiHosting();
builder.Services.AddMcpAppsHosting(options =>
{
    options.Policy.AllowReadOnlyToolsAutomatically = true; // auto-allow readOnlyHint: true on owning server
    options.Policy.AllowCrossServerCalls = false;          // deny cross-server tools/call and resources/read
    options.Policy.AllowOpenLinkHttp = false;              // HTTPS only for ui/open-link
    options.Policy.AllowModelContextUpdates = true;        // allow POST /api/mcp-apps/context
    options.RequireSessionBinding = true;                  // deny host calls that carry no session binding
    options.IncludeToolErrorDetails = false;               // keep raw tool exception text out of results
    options.CollisionPolicy = McpAppCollisionPolicy.PreferMcpApp; // see below
});

// Use the built-in McpClientAppHostBackend (or register a custom IMcpAppHostBackend)
builder.Services.AddMcpAppClientBackend();

// Wrap any AIAgent (A2uiAguiAgent, IntelligentUiAguiAgent, etc.) so mcp-app activities and model context flow automatically.
builder.Services.AddSingleton(sp =>
    new McpAppAguiBridgeAgent(
        sp.GetRequiredService<MyAgent>(),
        sp.GetService<McpAppHostOptions>(),
        sp.GetService<IMcpAppModelContextStore>(),
        sp.GetService<IMcpAppSessionAccessor>()));

var app = builder.Build();
app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");
app.MapAGUIServer(
    "/api/agui/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<McpAppAguiBridgeAgent>());
app.MapMcpAppHostEndpoints("/api/mcp-apps");
```

### Mediated Host Endpoints (`MapMcpAppHostEndpoints`)

| Endpoint | Purpose |
| --- | --- |
| `GET /api/mcp-apps/resource?appId=...` | Session-bound delivery of lazy-loaded HTML bundles exceeding `InlineHtmlMaxBytes` (default 64 KiB) with `Content-Security-Policy` and `X-Content-Type-Options: nosniff` |
| `POST /api/mcp-apps/tools/call` | Evaluates `McpAppBridgePolicy` + session ownership; returns `200` for allowed calls, `202` (`confirmation_required`) with a single-use cryptographic `confirmationToken` bound to `(appId, session, serverId, toolName, canonicalArgs)` for write/unannotated tools, or `403` when denied/tampered/replayed |
| `POST /api/mcp-apps/resources/read` | Mediates server-scoped text and binary (`BlobResourceContents`) `resources/read` requests for the owning MCP server |
| `POST /api/mcp-apps/context` | Accepts guest `ui/update-model-context` snapshots (enforcing `AllowModelContextUpdates`, session ownership, and `MaxModelContextChars`) so `McpAppAguiBridgeAgent` injects them into the next LLM turn |

### Model Context & Collision Policy

- **Model context reaches every rail.** Guest `ui/update-model-context` snapshots are stored per session. `McpAppAguiBridgeAgent` passes them to the wrapped agent both as a system message and as run-option extra context (`surfacekraft.extra_context`), which `A2uiAguiAgent`, `IntelligentUiWidgetAguiAgent`, and `IntelligentUiAguiAgent`'s `text` and `mcp_apps` rails fold into the prompts they rebuild from the AG-UI input. For pure `IChatClient` hosts, set `McpAppsChatClientOptions.ModelContextStore` (and `ModelContextScopeKeyResolver`) to prepend the same context.
- **Collision policy.** When an MCP App launches during a turn that also produced A2UI or Intelligent UI output, `McpAppHostOptions.CollisionPolicy` decides what the client sees: `AllowBoth` (default), `SuppressSecondaryUi` (once an `mcp-app` activity is emitted, later A2UI or Intelligent UI frames are dropped and assistant text is kept), or `PreferMcpApp` (same suppression, and the router also favors MCP Apps on `auto`). The bridge applies it, because it wraps the inner agents and is the only place that sees both kinds of frame.

### Live Streaming & Full SEP-1865 Lifecycle

- **Streaming partial input:** `UseMcpApps` uses `CompositeToolArgsDeltaExtractor` (same plugin architecture as Intelligent UI) to pre-fetch `ui://` HTML and stream `ui/notifications/tool-input-partial` (`status: "streaming_input"`) before `FunctionInvokingChatClient` executes the tool. When running inside an outer `McpAppEventContext` scope (such as `McpAppAguiBridgeAgent`), `McpAppsChatClient` forwards partial tool-input, preflight state, launch, and result events through that single outer sink instead of shadowing it. Register provider-specific adapters (Anthropic, Gemini, Bedrock) with `AddSurfacekraftToolArgsDeltaExtractor(...)`; full recipes are in [Intelligent UI](intelligent-ui.md#multi-provider-streaming-via-itoolargsdeltaextractor-plugins-zero-extra-packages). One registration serves both rails.
- **Cancellation:** stopping a run through `ActiveRunRegistry` cancels the in-flight tool call, and the host sends `ui/notifications/tool-cancelled` to the guest.
- **Full host lifecycle:** Supports rich `hostContext` (`theme`, `locale`, `timeZone`, `displayMode`, `availableDisplayModes`, `containerDimensions`), `ui/request-display-mode` (`inline` / `fullscreen` / `pip`), `ui/notifications/host-context-changed`, `ui/notifications/tool-cancelled`, and `ui/notifications/teardown`.

---

## Security Model & Diagnostics

Because guest MCP Apps can invoke `tools/call` and `resources/read` back through the host, `McpAppCspBuilder` and `McpAppBridgePolicy` enforce defense-in-depth defaults:

| Code | Severity | Check |
| --- | --- | --- |
| `MCPAPP001` | Error | Missing or invalid `ui://` resource URI |
| `MCPAPP002` | Error | Missing or empty HTML payload |
| `MCPAPP003` | Warning | Wildcard, malformed, or non-HTTPS origin stripped from `_meta.ui.csp` |
| `MCPAPP004` | Warning | Unsupported iframe permission stripped (allowed: `camera`, `microphone`, `geolocation`, `clipboard-read`, `clipboard-write`) |
| `MCPAPP005` | Error | Disallowed `ui/open-link` URL scheme (HTTPS only by default) |

> [!WARNING]
> Always render MCP Apps inside `<iframe sandbox="allow-scripts">` (never `allow-same-origin`), apply the compiled CSP from `McpAppCspBuilder`, clamp reported resize heights to `[50, 4000]` px, and require explicit user confirmation before executing non-read-only or destructive `tools/call` requests.

---

## Trying MCP Apps in the Playground

The Playground starts the built-in **MCP Apps Demo (Feature Flags)** server (`in-process://mcp-apps-demo`) automatically — no separate server process is required:

1. Launch the Surfacekraft Playground (`aspire run` or standalone).
2. Switch to the **MCP Apps** tab (or **Auto**).
3. Ask *"Show the feature flags in prod"* — the Playground renders the interactive Feature Flag Console inline, auto-allows read-only refreshes (`list_flags`) and audit log reads (`resources/read`), prompts for confirmation when applying a rollout change (`update_flag_rollout`), and escalates to a destructive confirmation prompt when engaging the kill switch (`kill_flag`).

To disable the built-in demo server, set `MCP_APPS_DEMO_ENABLED=false`.

> [!NOTE]
> To test against an external HTTP MCP Apps server instead (or connect from another host), run the standalone sample and add `http://localhost:5058/mcp` under **MCP servers**:
> ```powershell
> dotnet run --project samples/getting-started/08-McpAppsServer --urls http://localhost:5058
> ```
