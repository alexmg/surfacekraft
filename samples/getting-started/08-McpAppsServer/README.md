# 08 — MCP Apps Server (`Surfacekraft.McpApps`)

A minimal ASP.NET Core **MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`)** server demonstrating:

- `McpAppUiAttribute` tool linkage (`list_flags` → `ui://demo/feature-flags.html`) via `ModelContextProtocol.Extensions.Apps`
- Serving a self-contained `text/html;profile=mcp-app` bundle via `McpAppResourceBuilder`
- Read-only (`list_flags`), confirmation-gated write (`update_flag_rollout`), and destructive kill-switch (`kill_flag`) tools exercising Surfacekraft's `McpAppBridgePolicy`
- Guest `resources/read` loading per-flag audit logs from `ui://demo/flags/{flagKey}/audit.json`
- Stateful in-memory mutations visible immediately on subsequent reads and audit expansions

## Run

Surfacekraft Playground starts a built-in in-process Feature Flag Console MCP Apps server (`MCP Apps Demo (Feature Flags)`) automatically—just switch to the **MCP Apps** protocol tab and ask:

> *"Show the feature flags in prod"*

To run this standalone sample over Streamable HTTP for external MCP Apps hosts (or manual connection at `http://localhost:5058/mcp`):

```powershell
dotnet run --project samples/getting-started/08-McpAppsServer --urls http://localhost:5058
```

Or run it over stdio:

```powershell
dotnet run --project samples/getting-started/08-McpAppsServer -- --stdio
```

## Connect it from a host

On the host side, `AddMcpAppClient` connects this server at startup and registers its `ui://` tools with the MCP Apps backend (cached HTML is dropped when the server sends `notifications/resources/list_changed`):

```csharp
builder.Services.AddMcpAppClient(
    "flags",
    "Feature Flags",
    _ => new HttpClientTransport(new() { Endpoint = new Uri("http://localhost:5058/mcp") }));
```

Guest `ui/update-model-context` snapshots are stored per session and added to the next model turn on every rail (A2UI, Intelligent UI, and `UseMcpApps`). See [docs/mcp-apps.md](../../../docs/mcp-apps.md) for the bridge policy, collision policy, and session options.
