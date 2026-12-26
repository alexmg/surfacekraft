# 08 — MCP Apps Server (`Surfacekraft.McpApps`)

A minimal ASP.NET Core **MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`)** server demonstrating:

- `McpAppUiAttribute` tool linkage (`get_weather` → `ui://demo/weather-card.html`) via `ModelContextProtocol.Extensions.Apps`
- Serving a self-contained `text/html;profile=mcp-app` bundle via `McpAppResourceBuilder`
- Read-only (`get_weather`) vs. write (`set_weather_alert`) tools demonstrating Surfacekraft's `McpAppBridgePolicy` auto-allow and confirmation gating

## Run

Surfacekraft Playground starts a built-in in-process Weather MCP Apps server (`MCP Apps Demo (Weather)`) automatically—just switch to the **MCP Apps** protocol tab and ask:

> *"Check the weather in Melbourne"*

To run this standalone sample over Streamable HTTP for external MCP Apps hosts (or manual connection at `http://localhost:5058/mcp`):

```powershell
dotnet run --project samples/getting-started/08-McpAppsServer --urls http://localhost:5058
```

Or run it over stdio:

```powershell
dotnet run --project samples/getting-started/08-McpAppsServer -- --stdio
```
