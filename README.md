# Surfacekraft

[![CI](https://github.com/alexmg/surfacekraft/actions/workflows/ci.yml/badge.svg)](https://github.com/alexmg/surfacekraft/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/Surfacekraft.A2ui.AgentSdk.svg?label=NuGet)](https://www.nuget.org/packages/Surfacekraft.A2ui.AgentSdk)
[![License](https://img.shields.io/badge/License-Apache--2.0-blue.svg)](LICENSE)

Surfacekraft is an independent .NET SDK for the [A2UI](https://a2ui.org/) generative UI protocol (`v0.8`, `v0.9`, `v0.9.1`, and `v1.0`), [**Open Intelligent UI**](https://github.com/copilotkit/openintelligentui), and [**MCP Apps (SEP-1865)**](https://modelcontextprotocol.io/extensions/apps/overview). It includes `Microsoft.Extensions.AI` middleware, ASP.NET Core AG-UI and CopilotKit hosting packages, hybrid presentation routing, MCP Apps bridging, and a Roslyn source generator.

Core A2UI packages live under `Surfacekraft.A2ui.*`, with companion packages in `Surfacekraft.IntelligentUi` and `Surfacekraft.McpApps`. Docs are at [surfacekraft.dev](https://surfacekraft.dev).

## Packages

Runtime libraries target `net10.0` with trimming/Native AOT annotations, XML documentation, deterministic builds, and embedded SourceLink symbols; the Roslyn source generator targets `netstandard2.0`.

| Package | Target | Description |
|---|---|---|
| [`Surfacekraft.Abstractions`](src/Surfacekraft.Abstractions) | `net10.0` | Cross-protocol AOT-safe abstractions (`IToolArgsDeltaExtractor`, `ToolArgsDeltaExtractorBuilder`, `JsonElementToolArgsDeltaExtractor`, `McpAppCollisionPolicy`, `SurfacekraftDiagnostics`) |
| [`Surfacekraft.A2ui.AgentSdk`](src/Surfacekraft.A2ui.AgentSdk) | `net10.0` | Core SDK (catalogs, `A2uiCatalogSummaryBuilder`, Express & DirectJson formats, streaming parsers, validation, fluent builders, macros, skills, v1.0 RPC, OpenTelemetry diagnostics) |
| [`Surfacekraft.A2ui.AgentSdk.A2a`](src/Surfacekraft.A2ui.AgentSdk.A2a) | `net10.0` | Agent-to-Agent (A2A) extension advertisement, version negotiation, and typed data parts across A2UI, Intelligent UI (`IntelligentUiA2a`), and MCP Apps (`McpAppsA2a`) |
| [`Surfacekraft.A2ui.AgentSdk.AgentFramework`](src/Surfacekraft.A2ui.AgentSdk.AgentFramework) | `net10.0` | `A2uiAgentBuilder`, multi-rail `SurfacekraftAgentBuilder` (with `WithPresentationRouter`), `SendA2uiToClientToolset`, `A2uiSubagentMap`, `SurfacekraftSubagentMap`, and event/part converters |
| [`Surfacekraft.A2ui.Extensions.AI`](src/Surfacekraft.A2ui.Extensions.AI) | `net10.0` | `Microsoft.Extensions.AI` (`IChatClient`) delegating middleware (`UseA2ui`) with validation retries and Express → DirectJson fallback |
| [`Surfacekraft.A2ui.Hosting.AgUi`](src/Surfacekraft.A2ui.Hosting.AgUi) | `net10.0` | ASP.NET Core AG-UI progressive surface streaming (`A2uiAguiAgent`, `A2uiSurfaceEmitter`, `MapA2uiExpressEndpoint`) |
| [`Surfacekraft.A2ui.Hosting.CopilotKit`](src/Surfacekraft.A2ui.Hosting.CopilotKit) | `net10.0` | CopilotKit Runtime v2 companion endpoints (`MapCopilotKitRuntimeEndpoints` with A2UI, Intelligent UI, and MCP Apps capability flags) and `generative-ui-surface` envelope helpers |
| [`Surfacekraft.A2ui.SourceGenerator`](src/Surfacekraft.A2ui.SourceGenerator) | `netstandard2.0` (Analyzer) | Incremental Roslyn source generator emitting strongly-typed C# catalog builders and models at compile time |
| [`Surfacekraft.IntelligentUi`](src/Surfacekraft.IntelligentUi) | `net10.0` | Transport-neutral Open Intelligent UI `IChatClient` middleware (`UseIntelligentUi`), progressive streaming, `IntelligentUiValidator` (`IUI001`–`IUI007`), `IntelligentUiCspOptions`, typed `IntelligentUiHostFunctionRegistry` (session-bound confirmation tokens), OpenTelemetry diagnostics, and multi-rail presentation routers |
| [`Surfacekraft.IntelligentUi.Hosting.AgUi`](src/Surfacekraft.IntelligentUi.Hosting.AgUi) | `net10.0` | ASP.NET Core AG-UI hosting for Open Intelligent UI (`IntelligentUiWidgetAguiAgent`, 4-rail `IntelligentUiAguiAgent` with cross-rail model context, `MapIntelligentUiSandboxEndpoints`, `IIntelligentUiRunObserver`) |
| [`Surfacekraft.McpApps`](src/Surfacekraft.McpApps) | `net10.0` | Transport-neutral MCP Apps (SEP-1865 / `io.modelcontextprotocol/ui`) `IChatClient` middleware (`UseMcpApps`, nested `McpAppEventContext` forwarding), `McpClientAppHostBackend`, `AddMcpAppClient`, `McpAppClientSession` (timeouts & `resources/list_changed` invalidation), `IMcpAppResourceCache`, `IMcpAppModelContextStore`, single-use confirmation tokens, `RequireSessionBinding`, CSP/metadata validation, and OpenTelemetry diagnostics |
| [`Surfacekraft.McpApps.Hosting.AgUi`](src/Surfacekraft.McpApps.Hosting.AgUi) | `net10.0` | ASP.NET Core AG-UI bridge (`McpAppAguiBridgeAgent` with `McpAppCollisionPolicy`), mediated host endpoints (`MapMcpAppHostEndpoints`: `/resource`, `/tools/call`, `/resources/read`, `/context`), and `IMcpAppBridgeObserver` |

### Installation

```powershell
# A2UI core + Microsoft.Extensions.AI middleware
dotnet add package Surfacekraft.A2ui.AgentSdk --prerelease
dotnet add package Surfacekraft.A2ui.Extensions.AI --prerelease

# Optional: Open Intelligent UI & MCP Apps (add *.Hosting.AgUi for ASP.NET Core endpoints)
dotnet add package Surfacekraft.IntelligentUi --prerelease
dotnet add package Surfacekraft.McpApps --prerelease
```

### Build, test, and pack locally

```powershell
dotnet build Surfacekraft.slnx -c Release
dotnet test Surfacekraft.slnx -c Release --no-build
dotnet pack Surfacekraft.slnx -c Release --no-build -o ./artifacts/packages
./scripts/Verify-NuGetPackages.ps1 -PackagesDirectory ./artifacts/packages
```

## Check out the A2UI submodule

`Update-A2uiSubmodule.ps1` initializes the submodule if needed, applies sparse-checkout patterns, updates to the remote commit (unless you pass `-SkipRemoteUpdate`), and reapplies sparse-checkout.

```powershell
# Default: update to remote and apply sparse-checkout
./scripts/Update-A2uiSubmodule.ps1

# Stay on the pinned commit and only apply sparse-checkout
./scripts/Update-A2uiSubmodule.ps1 -SkipRemoteUpdate

# Target a different submodule path
./scripts/Update-A2uiSubmodule.ps1 -SubmodulePath A2UI
```

## Getting started samples

Start with these nine standalone .NET 10 projects in [`samples/getting-started`](samples/getting-started/README.md) before running the full Playground:

| Sample | Focus | LLM Required |
| --- | --- | --- |
| [`01-HelloA2ui`](samples/getting-started/01-HelloA2ui) | Offline `ParseResponse` and `OpenStream` with `BasicCatalog` | No |
| [`02-FluentBuilders`](samples/getting-started/02-FluentBuilders) | `Builder.V10` trees, flattening, schema validation, `FromJson` | No |
| [`03-CustomCatalogSourceGen`](samples/getting-started/03-CustomCatalogSourceGen) | Custom `catalog.json` compiled via `SourceGenerator` | No |
| [`04-ChatClientMiddleware`](samples/getting-started/04-ChatClientMiddleware) | `IChatClient` + `.UseA2ui(...)` streaming, retries & fallback | Yes (or Ollama) |
| [`05-CustomMacrosAndPruning`](samples/getting-started/05-CustomMacrosAndPruning) | `ComponentPruningTransformer`, `MacroDefinition` & `MacroExpander` | Yes (or Ollama) |
| [`06-AgUiServer`](samples/getting-started/06-AgUiServer) | Minimal ASP.NET Core AG-UI SSE host, `/api/express` & vanilla HTML/JS UI | Optional *(demo offline)* |
| [`07-IntelligentUiServer`](samples/getting-started/07-IntelligentUiServer) | Hybrid Open Intelligent UI ASP.NET Core host (Text + A2UI + Intelligent UI widgets), `A2uiCatalogSummaryBuilder`, host functions & CopilotKit `/info` | Yes (or Ollama) |
| [`08-McpAppsServer`](samples/getting-started/08-McpAppsServer) | Offline SEP-1865 MCP Apps server exposing `ui://` resources and read/write/destructive tools | No |
| [`09-MultiRailChatClient`](samples/getting-started/09-MultiRailChatClient) | Pure `IChatClient` console host composing `.UseA2ui()`, `.UseIntelligentUi()`, and `.UseMcpApps()` with zero ASP.NET Core | No |

## Surfacekraft Playground

The Playground lives in [`samples/Surfacekraft.A2ui.Playground`](samples/Surfacekraft.A2ui.Playground), a 4-rail .NET AG-UI backend (`A2UI`, `Intelligent UI`, `MCP Apps`, and `Auto` routing) with a Next.js frontend under [`ClientApp`](samples/Surfacekraft.A2ui.Playground/ClientApp). It ships two A2UI catalogs (Playground v1.0 and Code Analyzer v1 via the [Glider](https://glidermcp.com/) Roslyn MCP server), an in-process Feature Flag Console MCP App (`ui://demo/feature-flags.html`) with live `tool-input-partial` streaming (`UseMcpApps`), `styles.variables` and fullscreen/PiP host context, destructive confirmation prompts, cross-rail `ui/update-model-context`, and `iui:validation` / `iui:widget` telemetry in the Run tab. Switch model providers via `OPENAI_*` / `OPENAI_API_MODE`, `appsettings.json` (`Providers:Profiles`), or the Model providers drawer:

```powershell
# Aspire dev mode (recommended)
aspire run

# Static mode (build once with pnpm, then run .NET backend alone)
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp build:static
dotnet run -c Release --project samples/Surfacekraft.A2ui.Playground/Surfacekraft.A2ui.Playground.csproj
```

See [Interactive Playground & Model Providers](https://surfacekraft.dev/docs/playground-and-providers/) and [`samples/Surfacekraft.A2ui.Playground/README.md`](samples/Surfacekraft.A2ui.Playground/README.md) for configuring OpenAI, Azure AI Foundry, OpenRouter, or local Ollama/LM Studio/vLLM providers.

## AG-UI Hosting (`Surfacekraft.A2ui.Hosting.AgUi`)

[`Surfacekraft.A2ui.Hosting.AgUi`](src/Surfacekraft.A2ui.Hosting.AgUi) wraps A2UI 1.0 surface operations in AG-UI `ACTIVITY_SNAPSHOT` and `ACTIVITY_DELTA` events via [`A2uiAguiAgent`](src/Surfacekraft.A2ui.Hosting.AgUi/A2uiAguiAgent.cs) and [`A2uiSurfaceEmitter`](src/Surfacekraft.A2ui.Hosting.AgUi/Surfaces/A2uiSurfaceEmitter.cs).

### `OperationsPropertyName`

[`A2uiSurfaceEnvelopeOptions.OperationsPropertyName`](src/Surfacekraft.A2ui.Hosting.AgUi/Surfaces/A2uiSurfaceEnvelopeOptions.cs) sets the JSON property name for the A2UI operations array on `a2ui-surface` activity payloads. It defaults to `"operations"`, matching [`Surfacekraft.A2ui.Hosting.CopilotKit`](src/Surfacekraft.A2ui.Hosting.CopilotKit) (`generative-ui-surface`).

Upstream `@ag-ui/a2ui-middleware`, `@ag-ui/a2ui-toolkit`, and `@copilotkit/a2ui-renderer` in `a2ui-surface` mode expect `"a2ui_operations"` (`A2UI_OPERATIONS_KEY`) instead. Setting this option changes the property written to `ACTIVITY_SNAPSHOT` payloads, the RFC 6901 append path on `ACTIVITY_DELTA` patches (for example, `"/a2ui_operations/-"`), and the key read back from `RunAgentInput` history for follow-up turns. The value cannot be null or whitespace.

```csharp
using Surfacekraft.A2ui.Hosting.AgUi;

var options = new A2uiAguiAgentOptions
{
    Catalog = catalog,
    Envelope = new A2uiSurfaceEnvelopeOptions
    {
        OperationsPropertyName = "a2ui_operations",
    },
};
```

> **Note:** `options.UseCopilotKit(...)` replaces `options.Envelope` with `CopilotKitSurfaceEnvelope.CreateOptions(...)`, which resets the default to `"operations"`. If your client expects `a2ui_operations`, set `options.Envelope.OperationsPropertyName` *after* calling `.UseCopilotKit()`.

## Resources

- [surfacekraft.dev](https://surfacekraft.dev)
- [Official A2UI Specification & Website](https://a2ui.org/)
- [A2UI Git Repository](https://github.com/a2ui-project/a2ui)
- [Open Intelligent UI Git Repository](https://github.com/copilotkit/openintelligentui)
- [Official MCP Apps Documentation](https://modelcontextprotocol.io/extensions/apps/overview)
- [MCP Apps Git Repository (`ext-apps`)](https://github.com/modelcontextprotocol/ext-apps)
