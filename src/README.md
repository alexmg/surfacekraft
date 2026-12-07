# Surfacekraft Source Packages

This directory contains the packable NuGet libraries for **Surfacekraft**. Runtime libraries target `net10.0` (`Surfacekraft.A2ui.SourceGenerator` targets `netstandard2.0`); shared trimming/AOT analysis, XML documentation, deterministic build settings, embedded SourceLink symbols, SPDX license metadata (`Apache-2.0`), copyright (`Surfacekraft`), package icon, and per-package README configuration live in [`Directory.Build.props`](Directory.Build.props).

## Package Layout

- [`Surfacekraft.A2ui.AgentSdk`](Surfacekraft.A2ui.AgentSdk) — Core A2UI protocol SDK (`v0.8`–`v1.0`): schema/catalog loading, Express & DirectJson compilers/decompilers, streaming parsers, validator & payload repair, fluent v0.9/v1.0 component builders, macro expansion, skills, v1.0 RPC, and OpenTelemetry diagnostics. Depends only on `Microsoft.Extensions.Logging.Abstractions`.
- [`Surfacekraft.A2ui.AgentSdk.A2a`](Surfacekraft.A2ui.AgentSdk.A2a) — Agent-to-Agent (`A2A`) extension negotiation and `A2uiDataPart` transport helpers.
- [`Surfacekraft.A2ui.AgentSdk.AgentFramework`](Surfacekraft.A2ui.AgentSdk.AgentFramework) — `A2uiAgentBuilder`, `SendA2uiToClientToolset`, `A2uiSubagentMap` surface ownership routing, and batch/streaming event & part converters.
- [`Surfacekraft.A2ui.Extensions.AI`](Surfacekraft.A2ui.Extensions.AI) — `Microsoft.Extensions.AI` (`IChatClient`) delegating middleware (`UseA2ui`) with validation retry and Express → DirectJson fallback.
- [`Surfacekraft.A2ui.Hosting.AgUi`](Surfacekraft.A2ui.Hosting.AgUi) — ASP.NET Core AG-UI progressive surface streaming (`A2uiAguiAgent`, `A2uiSurfaceEmitter`, `MapA2uiExpressEndpoint`).
- [`Surfacekraft.A2ui.Hosting.CopilotKit`](Surfacekraft.A2ui.Hosting.CopilotKit) — CopilotKit Runtime v2 companion endpoints and `generative-ui-surface` envelope conventions.
- [`Surfacekraft.A2ui.SourceGenerator`](Surfacekraft.A2ui.SourceGenerator) — `netstandard2.0` incremental Roslyn source generator for custom A2UI catalogs.

## Build, Test, Pack & Verify

From the repository root:

```powershell
dotnet build Surfacekraft.slnx -c Release
dotnet test Surfacekraft.slnx -c Release --no-build
dotnet pack Surfacekraft.slnx -c Release --no-build -o ./artifacts/packages
./scripts/Verify-NuGetPackages.ps1 -PackagesDirectory ./artifacts/packages
```
