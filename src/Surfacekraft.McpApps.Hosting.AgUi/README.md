# Surfacekraft.McpApps.Hosting.AgUi

ASP.NET Core AG-UI hosting and mediated HTTP bridge for MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`), building on `Surfacekraft.McpApps` and `Surfacekraft.A2ui.Hosting.AgUi`.

## Highlights

- `McpAppAguiBridgeAgent` — Streams live `mcp-app` `ACTIVITY_SNAPSHOT` and `ACTIVITY_DELTA` events (including `tool-input-partial`, `tool-input`, and `tool-result`).
- `MapMcpAppHostEndpoints(...)` — Mediates `GET /resource`, `POST /tools/call` (with server-issued single-use confirmation challenge tokens), and `POST /resources/read`.
- `AddMcpAppsHosting(...)` — Registers options, sliding-TTL registry, confirmation token store, and `HttpContextMcpAppSessionAccessor`.
