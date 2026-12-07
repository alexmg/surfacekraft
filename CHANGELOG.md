# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html). Automated release entries are managed by [release-please](https://github.com/googleapis/release-please).

## [0.1.0-preview.1](https://github.com/alexmg/surfacekraft/releases/tag/v0.1.0-preview.1) (2026-12-08)

Initial preview release of **Surfacekraft** (`Surfacekraft.A2ui.*`), the .NET 10 SDK, middleware, hosting suite, and Roslyn source generator for the A2UI generative UI protocol (`v0.8`, `v0.9`, `v0.9.1`, and `v1.0`).

### Packages

- `Surfacekraft.A2ui.AgentSdk` — Core A2UI protocol SDK, catalog loading, Express DSL & DirectJson compilers/decompilers, streaming parser, schema validation, fluent C# builders, macros, skills, v1.0 RPC, and OpenTelemetry diagnostics.
- `Surfacekraft.A2ui.AgentSdk.A2a` — Agent-to-Agent (A2A) extension advertisement, version negotiation, and `A2uiDataPart` helpers.
- `Surfacekraft.A2ui.AgentSdk.AgentFramework` — `A2uiAgentBuilder`, `SendA2uiToClientToolset`, `A2uiSubagentMap`, and event/part converters.
- `Surfacekraft.A2ui.Extensions.AI` — `Microsoft.Extensions.AI` (`IChatClient`) `UseA2ui` delegating middleware with validation retries and Express-to-DirectJson fallback.
- `Surfacekraft.A2ui.Hosting.AgUi` — ASP.NET Core AG-UI progressive surface streaming (`A2uiAguiAgent`, `A2uiSurfaceEmitter`, `MapA2uiExpressEndpoint`) and configurable `OperationsPropertyName`.
- `Surfacekraft.A2ui.Hosting.CopilotKit` — CopilotKit Runtime v2 companion endpoints (`MapCopilotKitRuntimeEndpoints`) and `generative-ui-surface` envelope helpers.
- `Surfacekraft.A2ui.SourceGenerator` — Incremental Roslyn C# source generator emitting strongly-typed catalog builders, models, enums, and functions at compile time.