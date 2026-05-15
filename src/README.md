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

## Notes

- The SDK embeds `v0.8` and `v0.9` specification JSON files from the repository and falls back to loading from `specification/` when needed.
- Design intent is to stay close to existing Python/Kotlin behavior for easier cross-language maintenance.
