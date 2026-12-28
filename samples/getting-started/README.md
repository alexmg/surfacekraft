# Getting Started Samples

Nine small, standalone .NET 10 projects that introduce **Surfacekraft** one concept at a time—no Node.js, `pnpm`, Aspire, or Glider MCP required.

Samples **01–03**, **08**, and **09** run completely offline with zero API keys. Samples **04–07** connect to any OpenAI-compatible chat endpoint (including local Ollama).

## Learning path

| Sample | Type | External Requirements | Packages Used | Concept Added |
| --- | --- | --- | --- | --- |
| [`01-HelloA2ui`](01-HelloA2ui/) | Console | None (offline) | `AgentSdk` | `BasicCatalog`, `A2uiGenerator`, `ParseResponse`, `OpenStream` |
| [`02-FluentBuilders`](02-FluentBuilders/) | Console | None (offline) | `AgentSdk` | `Builder.V10`, `ComponentTreeFlattener`, `Validator.Validate`, `FromJson` |
| [`03-CustomCatalogSourceGen`](03-CustomCatalogSourceGen/) | Console | None (offline) | `AgentSdk`, `SourceGenerator` | Custom `catalog.json` → typed C# builders at compile time |
| [`04-ChatClientMiddleware`](04-ChatClientMiddleware/) | Console | OpenAI-compatible LLM or Ollama | `AgentSdk`, `Extensions.AI`, `Microsoft.Extensions.AI.OpenAI`, `OpenAI` | `.UseA2ui(...)` streaming, retries, Express → DirectJson fallback |
| [`05-CustomMacrosAndPruning`](05-CustomMacrosAndPruning/) | Console | OpenAI-compatible LLM or Ollama | `AgentSdk`, `Extensions.AI`, `Microsoft.Extensions.AI.OpenAI`, `OpenAI` | `ComponentPruningTransformer`, `MacroDefinition`, `MacroExpander` |
| [`06-AgUiServer`](06-AgUiServer/) | Web | OpenAI-compatible LLM or Ollama *(demo & `/api/express` work offline)* | `AgentSdk`, `Extensions.AI`, `Hosting.AgUi`, `Microsoft.Extensions.AI.OpenAI`, `OpenAI` | ASP.NET Core AG-UI SSE host, `/api/express`, interactive Basic Catalog HTML/JS UI |
| [`07-IntelligentUiServer`](07-IntelligentUiServer/) | Web | OpenAI-compatible LLM or Ollama *(`/api/copilotkit/info` works offline)* | `AgentSdk`, `Extensions.AI`, `Hosting.AgUi`, `Hosting.CopilotKit`, `IntelligentUi`, `IntelligentUi.Hosting.AgUi`, `Microsoft.Extensions.AI.OpenAI`, `OpenAI` | Hybrid Open Intelligent UI AG-UI host (Text + A2UI + Intelligent UI widgets) with `ChatClientPresentationRouter`, `A2uiCatalogSummaryBuilder`, and `MapIntelligentUiSandboxEndpoints` |
| [`08-McpAppsServer`](08-McpAppsServer/) | Web | None (offline MCP server at `/mcp`) | `McpApps`, `ModelContextProtocol.AspNetCore`, `ModelContextProtocol.Extensions.Apps` | ASP.NET Core MCP Apps (SEP-1865) server with `McpAppUiAttribute`, `ui://` HTML console, `resources/read` audit logs, and read/write/destructive tools |
| [`09-MultiRailChatClient`](09-MultiRailChatClient/) | Console | None (offline) | `AgentSdk`, `Extensions.AI`, `IntelligentUi`, `McpApps` | Pure `Microsoft.Extensions.AI` middleware composition (`.UseA2ui()`, `.UseIntelligentUi()`, `.UseMcpApps()`) with zero ASP.NET Core or AG-UI dependencies |

## Quick start (offline)

```powershell
dotnet run --project samples/getting-started/01-HelloA2ui/01-HelloA2ui.csproj
dotnet run --project samples/getting-started/02-FluentBuilders/02-FluentBuilders.csproj
dotnet run --project samples/getting-started/03-CustomCatalogSourceGen/03-CustomCatalogSourceGen.csproj
dotnet run --project samples/getting-started/09-MultiRailChatClient/09-MultiRailChatClient.csproj
```

## Environment variables (samples 04–06)

| Variable | Default | Description |
| --- | --- | --- |
| `OPENAI_API_KEY` | *(required unless `OPENAI_ENDPOINT` is set)* | API key for OpenAI or compatible provider |
| `OPENAI_ENDPOINT` | OpenAI default | Custom OpenAI-compatible base URL (e.g. `http://localhost:11434/v1` for Ollama) |
| `OPENAI_MODEL` | `gpt-5.4-mini` | Chat model name |

## Next steps

- Full multi-provider, React/Next.js, design-system, and Roslyn MCP demo: [`samples/Surfacekraft.A2ui.Playground`](../Surfacekraft.A2ui.Playground)
- Documentation guides: [`docs/getting-started.md`](../../docs/getting-started.md), [`docs/builders-and-source-generator.md`](../../docs/builders-and-source-generator.md), [`docs/extensions-ai.md`](../../docs/extensions-ai.md), [`docs/hosting-agui-and-copilotkit.md`](../../docs/hosting-agui-and-copilotkit.md)
