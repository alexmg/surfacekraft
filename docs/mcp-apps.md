# MCP Apps (`Surfacekraft.McpApps`)

**`Surfacekraft.McpApps`** adds **MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`)** support to Surfacekraft as a standalone, AOT-compatible companion package built on the official [`ModelContextProtocol.Extensions.Apps`](https://www.nuget.org/packages/ModelContextProtocol.Extensions.Apps) C# SDK.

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

## Hosting & Mediating MCP Apps over AG-UI

```csharp
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.McpApps;

builder.Services.AddA2uiAguiHosting();
builder.Services.AddMcpAppsHosting(options =>
{
    options.Policy.AllowReadOnlyToolsAutomatically = true; // auto-allow readOnlyHint: true on owning server
    options.Policy.AllowCrossServerCalls = false;          // deny cross-server tools/call and resources/read
    options.Policy.AllowOpenLinkHttp = false;              // HTTPS only for ui/open-link
});

// Implement IMcpAppHostBackend to connect host endpoints to your MCP clients.
builder.Services.AddSingleton<IMcpAppHostBackend, MyMcpBackend>();

// Wrap any AIAgent (A2uiAguiAgent, IntelligentUiAguiAgent, etc.) so mcp-app activities stream live.
builder.Services.AddSingleton(sp =>
    new McpAppAguiBridgeAgent(sp.GetRequiredService<MyAgent>()));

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
| `GET /api/mcp-apps/resource?appId=...` | Serves lazy-loaded HTML bundles exceeding `InlineHtmlMaxBytes` (default 64 KiB) with `Content-Security-Policy` and `X-Content-Type-Options: nosniff` |
| `POST /api/mcp-apps/tools/call` | Evaluates `McpAppBridgePolicy`; returns `200` for allowed calls, `202` (`confirmation_required`) for write/unannotated tools until re-submitted with `confirmed: true`, or `403` when denied |
| `POST /api/mcp-apps/resources/read` | Mediates server-scoped `resources/read` requests for the owning MCP server |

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

1. Start the sample MCP Apps server:
   ```powershell
   dotnet run --project samples/getting-started/08-McpAppsServer --urls http://localhost:5058
   ```
2. Launch the Surfacekraft Playground (`aspire run` or standalone), open **MCP servers**, and add an HTTP server at `http://localhost:5058/mcp`.
3. Ask *"Show the feature flags in prod"* — the Playground renders the interactive Feature Flag Console inline, auto-allows read-only refreshes (`list_flags`) and audit log reads (`resources/read`), prompts for confirmation when applying a rollout change (`update_flag_rollout`), and escalates to a destructive confirmation prompt when engaging the kill switch (`kill_flag`).
