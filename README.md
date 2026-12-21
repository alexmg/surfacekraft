# Surfacekraft

[![CI](https://github.com/alexmg/surfacekraft/actions/workflows/ci.yml/badge.svg)](https://github.com/alexmg/surfacekraft/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/Surfacekraft.A2ui.AgentSdk.svg?label=NuGet)](https://www.nuget.org/packages/Surfacekraft.A2ui.AgentSdk)
[![License](https://img.shields.io/badge/License-Apache--2.0-blue.svg)](LICENSE)

**Surfacekraft** is the idiomatic .NET SDK, `Microsoft.Extensions.AI` middleware, ASP.NET Core AG-UI / CopilotKit hosting suite, and Roslyn source generator for the [**A2UI** (Agent-to-User Interface)](https://a2ui.org/) generative UI protocol across versions `v0.8`, `v0.9`, `v0.9.1`, and `v1.0`.

> **About the name:** Surfacekraft (*"crafting UI surfaces"*) is an independent, community-maintained .NET SDK implementing the open [A2UI specification](https://a2ui.org/). All packages live under the `Surfacekraft.A2ui.*` namespace and NuGet prefix. Documentation is published at [surfacekraft.dev](https://surfacekraft.dev).

## Packages

Runtime libraries target `net10.0` with trimming/Native AOT annotations, XML documentation, deterministic builds, and embedded SourceLink symbols; the Roslyn source generator targets `netstandard2.0`.

| Package | Target | Description |
|---|---|---|
| [`Surfacekraft.A2ui.AgentSdk`](src/Surfacekraft.A2ui.AgentSdk) | `net10.0` | Core SDK (catalogs, Express & DirectJson formats, streaming parsers, validation, fluent builders, macros, skills, v1.0 RPC, OpenTelemetry diagnostics) with minimal dependencies |
| [`Surfacekraft.A2ui.AgentSdk.A2a`](src/Surfacekraft.A2ui.AgentSdk.A2a) | `net10.0` | Agent-to-Agent (A2A) extension advertisement, version negotiation, and `A2uiDataPart` helpers |
| [`Surfacekraft.A2ui.AgentSdk.AgentFramework`](src/Surfacekraft.A2ui.AgentSdk.AgentFramework) | `net10.0` | `A2uiAgentBuilder`, `SendA2uiToClientToolset`, `A2uiSubagentMap`, and event/part converters |
| [`Surfacekraft.A2ui.Extensions.AI`](src/Surfacekraft.A2ui.Extensions.AI) | `net10.0` | `Microsoft.Extensions.AI` (`IChatClient`) delegating middleware (`UseA2ui`) with validation retries and Express → DirectJson fallback |
| [`Surfacekraft.A2ui.Hosting.AgUi`](src/Surfacekraft.A2ui.Hosting.AgUi) | `net10.0` | ASP.NET Core AG-UI progressive surface streaming (`A2uiAguiAgent`, `A2uiSurfaceEmitter`, `MapA2uiExpressEndpoint`) |
| [`Surfacekraft.A2ui.Hosting.CopilotKit`](src/Surfacekraft.A2ui.Hosting.CopilotKit) | `net10.0` | CopilotKit Runtime v2 companion endpoints (`MapCopilotKitRuntimeEndpoints`) and `generative-ui-surface` envelope helpers |
| [`Surfacekraft.A2ui.SourceGenerator`](src/Surfacekraft.A2ui.SourceGenerator) | `netstandard2.0` (Analyzer) | Incremental Roslyn source generator emitting strongly-typed C# catalog builders and models at compile time |

### Installation

```powershell
dotnet add package Surfacekraft.A2ui.AgentSdk --prerelease
dotnet add package Surfacekraft.A2ui.Extensions.AI --prerelease
```

#### Consuming from GitHub Packages (staging)

Staging pre-releases are also published to the GitHub Packages NuGet feed (`https://nuget.pkg.github.com/alexmg/index.json`). Authenticate with a GitHub token that has `read:packages` scope:

```powershell
dotnet nuget add source "https://nuget.pkg.github.com/alexmg/index.json" `
  --name github-alexmg `
  --username <GITHUB_USERNAME> `
  --password <GITHUB_PAT>
```

### Build, Test & Pack Locally

```powershell
dotnet build Surfacekraft.slnx -c Release
dotnet test Surfacekraft.slnx -c Release --no-build
dotnet pack Surfacekraft.slnx -c Release --no-build -o ./artifacts/packages
./scripts/Verify-NuGetPackages.ps1 -PackagesDirectory ./artifacts/packages
```

## Checkout A2UI submodule

The `Update-A2uiSubmodule.ps1` performs these operations in order:

- Initializes the submodule if needed
- Applies the required sparse-checkout patterns
- Updates the submodule to remote (unless you skip)
- Reapplies sparse-checkout

Default behavior (includes remote update):

```powershell
./scripts/Update-A2uiSubmodule.ps1
```

Keep current submodule commit, only enforce sparse-checkout:

```powershell
./scripts/Update-A2uiSubmodule.ps1 -SkipRemoteUpdate
```

Target a different submodule path:

```powershell
./scripts/Update-A2uiSubmodule.ps1 -SubmodulePath A2UI
```

## Getting Started Samples

Start with six small, standalone .NET 10 projects in [`samples/getting-started`](samples/getting-started/README.md) before diving into the full Playground:

| Sample | Focus | LLM Required |
| --- | --- | --- |
| [`01-HelloA2ui`](samples/getting-started/01-HelloA2ui) | Offline `ParseResponse` and `OpenStream` with `BasicCatalog` | No |
| [`02-FluentBuilders`](samples/getting-started/02-FluentBuilders) | `Builder.V10` trees, flattening, schema validation, `FromJson` | No |
| [`03-CustomCatalogSourceGen`](samples/getting-started/03-CustomCatalogSourceGen) | Custom `catalog.json` compiled via `SourceGenerator` | No |
| [`04-ChatClientMiddleware`](samples/getting-started/04-ChatClientMiddleware) | `IChatClient` + `.UseA2ui(...)` streaming, retries & fallback | Yes (or Ollama) |
| [`05-CustomMacrosAndPruning`](samples/getting-started/05-CustomMacrosAndPruning) | `ComponentPruningTransformer`, `MacroDefinition` & `MacroExpander` | Yes (or Ollama) |
| [`06-AgUiServer`](samples/getting-started/06-AgUiServer) | Minimal ASP.NET Core AG-UI SSE host, `/api/express` & vanilla HTML/JS UI | Optional *(demo offline)* |

## Surfacekraft Playground

The interactive Playground sample lives in [`samples/Surfacekraft.A2ui.Playground`](samples/Surfacekraft.A2ui.Playground) (.NET AG-UI backend + static/proxy host) with its Next.js A2UI 1.0 frontend nested under [`samples/Surfacekraft.A2ui.Playground/ClientApp`](samples/Surfacekraft.A2ui.Playground/ClientApp). It includes both the **Playground v1.0** catalog and a switchable **Code Analyzer v1** catalog backed by the [Glider](https://glidermcp.com/) Roslyn MCP server (`dotnet tool exec "glider@*"`, verified automatically during build) for live `.sln`/`.slnx`/`.csproj` static analysis, runtime workspace switching/reloading, Run-tab tool telemetry, and unified multi-provider model switching (`OPENAI_*` / `OPENAI_API_MODE`, `appsettings.json` `Providers:Profiles`, and the runtime **Model providers** drawer):

```powershell
# Aspire dev mode (recommended)
aspire run

# Static mode (build once with pnpm, then run .NET backend alone)
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp build:static
dotnet run -c Release --project samples/Surfacekraft.A2ui.Playground/Surfacekraft.A2ui.Playground.csproj
```

See [Interactive Playground & Model Providers](docs/playground-and-providers.md) and [`samples/Surfacekraft.A2ui.Playground/README.md`](samples/Surfacekraft.A2ui.Playground/README.md) for configuring OpenAI, Azure AI Foundry, OpenRouter, or local Ollama/LM Studio/vLLM providers.

## AG-UI Hosting (`Surfacekraft.A2ui.Hosting.AgUi`)

[`Surfacekraft.A2ui.Hosting.AgUi`](src/Surfacekraft.A2ui.Hosting.AgUi) wraps A2UI 1.0 surface operations in AG-UI `ACTIVITY_SNAPSHOT` and `ACTIVITY_DELTA` events via [`A2uiAguiAgent`](src/Surfacekraft.A2ui.Hosting.AgUi/A2uiAguiAgent.cs) and [`A2uiSurfaceEmitter`](src/Surfacekraft.A2ui.Hosting.AgUi/Surfaces/A2uiSurfaceEmitter.cs).

### `OperationsPropertyName`

[`A2uiSurfaceEnvelopeOptions.OperationsPropertyName`](src/Surfacekraft.A2ui.Hosting.AgUi/Surfaces/A2uiSurfaceEnvelopeOptions.cs) configures the JSON property name on the `a2ui-surface` activity `content` object that holds the array of A2UI operations (default: `"operations"`).

**Why it exists:** Different AG-UI/A2UI frontends use different property names for that array. By default, `Surfacekraft.A2ui.Hosting.AgUi` and [`Surfacekraft.A2ui.Hosting.CopilotKit`](src/Surfacekraft.A2ui.Hosting.CopilotKit) (`generative-ui-surface`) emit `content.operations`, whereas upstream `@ag-ui/a2ui-middleware`, `@ag-ui/a2ui-toolkit`, and `@copilotkit/a2ui-renderer` in `a2ui-surface` mode expect `content.a2ui_operations` (`A2UI_OPERATIONS_KEY`). Making the property name configurable lets `.NET` server hosts interoperate with upstream AG-UI/A2UI clients (or custom envelopes) without client-side payload rewriting.

**What it does:**

- **Initial snapshots (`ACTIVITY_SNAPSHOT`):** `A2uiSurfaceEmitter.CreateSurface` writes the initial `createSurface` operation array under `content[OperationsPropertyName]` (for example, `content.a2ui_operations`).
- **Incremental patches (`ACTIVITY_DELTA`):** `A2uiSurfaceEmitter.UpsertComponents` and `UpdateDataModel` append operations using `FormatOperationsAppendPath()`, emitting an RFC 6901-escaped JSON Pointer path such as `"/a2ui_operations/-"`.
- **Multi-turn history extraction:** `A2uiAguiAgent`, `AguiConversationInspector` (`FindTargetPriorSurface`, `ExtractSurfacesFromHistory`, `ParseActivitySurface`), and `UseCopilotKit()`'s `PriorSurfaceResolver` read from the configured property name when reconstructing prior surfaces from incoming `RunAgentInput` history for in-place follow-up edits.
- **Validation:** `A2uiAguiAgentOptions.Validate()` and `A2uiSurfaceEmitter` require a non-null, non-whitespace property name.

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

> **Note:** `options.UseCopilotKit(...)` replaces `options.Envelope` with `CopilotKitSurfaceEnvelope.CreateOptions(...)` (which defaults to `"operations"`). If your client expects `a2ui_operations`, set `options.Envelope.OperationsPropertyName = "a2ui_operations"` *after* calling `.UseCopilotKit()`.

## Resources

- [Surfacekraft Documentation (`docs/`)](docs/README.md) · [surfacekraft.dev](https://surfacekraft.dev)
- [Official A2UI Specification & Website](https://a2ui.org/)
- [A2UI Git Repository](https://github.com/a2ui-project/a2ui)
- [Agent SDK Development Guide](https://github.com/a2ui-project/a2ui/blob/main/agent_sdks/agent_sdk_guide.md)
