# A2UI .NET Agent SDK (Microsoft Agent Framework aligned)

This directory contains a .NET implementation of the A2UI Agent SDK, structured to mirror the Python and Kotlin SDKs:

- `A2UI.AgentSdk/Core`: shared protocol constants and inference interface
- `A2UI.AgentSdk/Schema`: catalog loading, schema manager, validator, modifiers
- `A2UI.AgentSdk/Parser`: response parser, payload fixer, response parts
- `A2UI.AgentSdk/BasicCatalog`: built-in A2UI basic catalog provider
- `A2UI.AgentSdk/A2A`: A2A transport helpers for A2UI payloads
- `A2UI.AgentSdk/AgentFramework`: toolset pattern aligned with Microsoft Agent Framework tool conventions

## Build

```powershell
cd agent_sdks\dotnet
dotnet build a2ui-agent-dotnet.slnx
```

## Test

```powershell
cd agent_sdks\dotnet
dotnet test a2ui-agent-dotnet.slnx
```

## Conformance runner tests

The test project includes YAML-driven conformance runners:

- `Conformance/ParserConformanceTests.cs` executes `agent_sdks/conformance/suites/parser.yaml`.
- `Conformance/A2aIntegrationConformanceTests.cs` executes supported actions from `agent_sdks/conformance/suites/a2a_integration.yaml`.

## What's Implemented

The table below maps each section of the [Agent SDK Development Guide](https://github.com/a2ui-project/a2ui/blob/main/agent_sdks/agent_sdk_guide.md) to its .NET implementation status.

| Guide Section | Feature | Status |
|---|---|---|
| §2 Core Interfaces | `CatalogConfig`, `A2uiCatalog`, `IInferenceStrategy` | ✅ |
| §2 Core Interfaces | `A2uiSchemaManager` (schema-driven prompt generation) | ✅ |
| §2 Core Interfaces | `A2uiTemplateManager` (template-driven prompt generation) | ❌ Not implemented |
| §2 Core Interfaces | `A2uiValidator` (integrity, topology, depth limits, path syntax) | ✅ |
| §2 Core Interfaces | `PayloadFixer` (trailing commas, malformed JSON) | ✅ |
| §3 Schema Management | Bundled resource loading (`v0.8`, `v0.9`) | ✅ |
| §3 Schema Management | Filesystem fallback for local development | ✅ |
| §3 Schema Management | Version awareness | ✅ |
| §4 Prompt Engineering | Schema pruning (components and messages) | ✅ |
| §4 Prompt Engineering | Few-shot example loading and injection | ✅ |
| §4 Prompt Engineering | Standard `<a2ui-json>` prompt tags | ✅ |
| §5 Streaming Parser | `A2uiStreamParser` (chunk-buffered, incremental) | ❌ Not implemented |
| §6 Parsing & Validation | Tag detection, extraction, markdown sanitization | ✅ |
| §6 Parsing & Validation | `ParseResponseToParts` (batch, non-streaming) | ✅ |
| §7 Transport & A2A | `CreateA2uiPart`, `IsA2uiPart`, MIME type marking | ✅ |
| §7 Transport & A2A | `GetA2uiAgentExtension` | ✅ |
| §8 Basic Catalog | `BasicCatalog.GetConfig()` | ✅ |
| §9 Agent Framework | `SendA2uiToClientToolset` with dynamic providers and validation | ✅ |
| §9 Agent Framework | `A2uiAgentBuilder` fluent API | ✅ |
| §9 Agent Framework | Part Converters (Tool-to-Part, Text-to-Part) | ❌ Not implemented |
| §9 Agent Framework | Event Converters (framework event stream integration) | ❌ Not implemented |

See [GAPS.md](GAPS.md) for a detailed breakdown of missing implementation and test coverage.

## Notes

- The SDK embeds `v0.8` and `v0.9` specification JSON files from the repository and falls back to loading from `specification/` when needed.
- Design intent is to stay close to existing Python/Kotlin behavior for easier cross-language maintenance.
