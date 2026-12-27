# Surfacekraft.McpApps

**MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`)** support for .NET 10, `Microsoft.Extensions.AI`, `ModelContextProtocol.Extensions.Apps`, and ASP.NET Core AG-UI hosts.

## Features

- **Server Authoring Helpers:** Builds on `ModelContextProtocol.Extensions.Apps` with `ui://` resource helpers (`text/html;profile=mcp-app`), strict `_meta.ui.csp` sanitization, and structured diagnostics (`MCPAPP001`–`MCPAPP005`).
- **Metadata Normalization:** Reads both modern nested `_meta.ui.resourceUri` and legacy `_meta["ui/resourceUri"]` tool metadata without reflection (trim & Native AOT safe).
- **Deterministic AG-UI Bridge:** `McpAppToolWrapper` (`DelegatingAIFunction`) intercepts MCP tool calls that carry a `ui://` resource URI, emits ordered `ACTIVITY_SNAPSHOT` / `ACTIVITY_DELTA` events (`activityType: "mcp-app"`), and preserves the standard text/JSON tool result for graceful fallback.
- **Deny-by-Default Host Mediation:** `McpAppBridgePolicy` and `MapMcpAppHostEndpoints(...)` mediate guest-initiated `tools/call` and `resources/read` requests scoped to the owning MCP server, auto-allowing read-only tools while gating write/unknown tools behind explicit confirmation.

## Quick Start

```csharp
using Surfacekraft.McpApps;

builder.Services.AddMcpAppsHosting(options =>
{
    options.Policy.AllowReadOnlyToolsAutomatically = true;
    options.Policy.AllowCrossServerCalls = false;
});

app.MapMcpAppHostEndpoints("/api/mcp-apps");
```

See the full guide at [docs/mcp-apps.md](https://github.com/alexmg/surfacekraft/blob/main/docs/mcp-apps.md).
