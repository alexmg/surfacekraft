# A2UI.NET Source Packages

This directory contains the packable multi-targeted NuGet libraries for **A2UI.NET**. Shared multi-targeting (`net8.0;net9.0;net10.0`), trimming/AOT analysis, XML documentation, deterministic build settings, embedded SourceLink symbols, SPDX license metadata (`Apache-2.0`), package icon, and per-package README configuration live in [`Directory.Build.props`](Directory.Build.props).

## Package Layout

- [`A2UI.AgentSdk`](A2UI.AgentSdk) — Core A2UI protocol SDK (`v0.8`–`v1.0`): schema/catalog loading, Express & DirectJson compilers/decompilers, streaming parsers, validator & payload repair, fluent v0.9/v1.0 component builders, macro expansion, skills, v1.0 RPC, and OpenTelemetry diagnostics. Depends only on `Microsoft.Extensions.Logging.Abstractions`.
- [`A2UI.AgentSdk.A2A`](A2UI.AgentSdk.A2A) — Agent-to-Agent (`A2A`) extension negotiation and `A2uiDataPart` transport helpers.
- [`A2UI.AgentSdk.AgentFramework`](A2UI.AgentSdk.AgentFramework) — `A2uiAgentBuilder`, `SendA2uiToClientToolset`, `A2uiSubagentMap` surface ownership routing, and batch/streaming event & part converters.
- [`A2UI.Extensions.AI`](A2UI.Extensions.AI) — `Microsoft.Extensions.AI` (`IChatClient`) delegating middleware (`UseA2ui`) with validation retry and Express → DirectJson fallback.
- [`A2UI.Hosting.AGUI`](A2UI.Hosting.AGUI) — ASP.NET Core AG-UI progressive surface streaming (`A2uiAguiAgent`, `A2uiSurfaceEmitter`, `MapA2uiExpressEndpoint`).
- [`A2UI.Hosting.CopilotKit`](A2UI.Hosting.CopilotKit) — CopilotKit Runtime v2 companion endpoints and `generative-ui-surface` envelope conventions.
- [`A2UI.SourceGenerator`](A2UI.SourceGenerator) — `netstandard2.0` incremental Roslyn source generator for custom A2UI catalogs.

## Build, Test, Pack & Verify

From the repository root:

```powershell
dotnet build a2ui-agent-dotnet.slnx -c Release
dotnet test a2ui-agent-dotnet.slnx -c Release --no-build
dotnet pack a2ui-agent-dotnet.slnx -c Release --no-build -o ./artifacts/packages
./scripts/Verify-NuGetPackages.ps1 -PackagesDirectory ./artifacts/packages
```
