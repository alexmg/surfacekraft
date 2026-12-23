# 08 — MCP Apps Server (`Surfacekraft.McpApps`)

A minimal ASP.NET Core **MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`)** server demonstrating:

- `McpAppUiAttribute` tool linkage (`get_weather` → `ui://demo/weather-card.html`) via `ModelContextProtocol.Extensions.Apps`
- Serving a self-contained `text/html;profile=mcp-app` bundle via `McpAppResourceBuilder`
- Read-only (`get_weather`) vs. write (`set_weather_alert`) tools demonstrating Surfacekraft's `McpAppBridgePolicy` auto-allow and confirmation gating

## Run

```powershell
dotnet run --project samples/getting-started/08-McpAppsServer --urls http://localhost:5058
```

Then connect the **Surfacekraft Playground** (open **MCP servers** → Add HTTP server → `http://localhost:5058/mcp`) or any MCP Apps host and ask:

> *"Check the weather in Melbourne"*
