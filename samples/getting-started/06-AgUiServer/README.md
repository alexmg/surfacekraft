# 06 — AG-UI Server (Minimal ASP.NET Core SSE Host)

Turns Sample 04 into a streaming ASP.NET Core web service with a zero-build, interactive Basic Catalog v1.0 UI (`wwwroot/index.html`)—no Node.js, `pnpm`, Aspire, or Glider MCP required.

## What it demonstrates

- `builder.Services.AddA2uiAguiHosting()` and `A2uiAguiAgent` with `BasicCatalog.GetConfig(A2uiVersion.V10)`
- `app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run")` before `app.MapAGUIServer(...)` so multi-turn `role: "activity"` snapshots are preserved
- `app.MapA2uiExpressEndpoint("/api/express")` backed by `A2uiExpressDecompilerService`
- `wwwroot/index.html` — vanilla HTML/CSS/JS renderer covering 16 core A2UI v1.0 Basic Catalog components (`Card`, `Column`, `Row`, `List`, `Tabs`, `Modal`, `Text`, `Divider`, `Image`, `Icon`, `Button`, `TextField`, `CheckBox`, `ChoicePicker`, `Slider`, `DateTimeInput`), live `@path` bindings, RFC 6902 `ACTIVITY_DELTA` patching, button `Event(...)` actions, and a collapsible SSE/JSON/Express inspector
- `agui-server.http` — ready-to-run Turn 1, Turn 2 (in-place edit), and `/api/express` HTTP requests

## Run

```powershell
# OpenAI
$env:OPENAI_API_KEY = "sk-..."
dotnet run --project samples/getting-started/06-AgUiServer/06-AgUiServer.csproj

# Local Ollama
$env:OPENAI_ENDPOINT = "http://localhost:11434/v1"
$env:OPENAI_MODEL = "qwen3.5:9b"
dotnet run --project samples/getting-started/06-AgUiServer/06-AgUiServer.csproj
```

Even without LLM credentials, you can start the server, open the printed URL, click **Load Demo Surface** to interact with the Basic Catalog renderer, and click **Decompile Express** to call `/api/express`.

## Going further

For richer catalogs (charts, maps, graphs, tables), React 19 + Next.js, design systems, multi-provider switching, and Roslyn MCP tooling, continue to [`samples/Surfacekraft.A2ui.Playground`](../../Surfacekraft.A2ui.Playground).
