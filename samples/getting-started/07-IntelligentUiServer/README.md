# 07 — Hybrid Open Intelligent UI Server

Minimal ASP.NET Core AG-UI + CopilotKit Runtime v2 host combining:

- **Direct text** responses via `IChatClient`
- **A2UI v1.0** structured surfaces via `A2uiAguiAgent`
- **Intelligent UI Widgets** (`generateSandboxedUi` / wire activity `open-generative-ui`) sandboxed widgets via `IntelligentUiWidgetAguiAgent`
- **Automatic presentation routing** via `IntelligentUiAguiAgent` + `ChatClientPresentationRouter` (with per-request `forwardedProps.rail` override: `"auto"`, `"a2ui"`, `"intelligent-ui"`, or `"text"`).

## Run

```powershell
$env:OPENAI_API_KEY = "sk-..."
dotnet run --project samples/getting-started/07-IntelligentUiServer/07-IntelligentUiServer.csproj
```

Inspect runtime capabilities at `GET http://localhost:5000/api/copilotkit/info` (advertises both `a2uiEnabled: true` and `openGenerativeUIEnabled: true`).
