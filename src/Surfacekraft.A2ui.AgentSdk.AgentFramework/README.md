# Surfacekraft.A2ui.AgentSdk.AgentFramework

Agent orchestration, prompt construction, toolset, sub-agent surface ownership routing, and event/part converters for **Surfacekraft**.

## Features

- **`A2uiAgentBuilder`:** Fluent builder for configuring catalogs, schema modifiers, component/message pruning, client UI capabilities, and system prompt generation.
- **`SendA2uiToClientToolset`:** Tool wrapper (`send_a2ui_json_to_client`) with payload repair and catalog schema validation.
- **`A2uiSubagentMap`:** Multi-agent surface ownership tracking, conflict detection (`SurfaceIdAlreadyExistsError`), client event routing, and data-model scoping.
- **`ToolToPartConverter`, `TextToPartConverter` & `EventToPartConverter<TEvent>`:** Batch and streaming conversion of LLM responses and tool results into `A2uiDataPart` payloads.

## Quick Start

```csharp
using Surfacekraft.A2ui.AgentSdk.AgentFramework;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;

string systemPrompt = new A2uiAgentBuilder()
    .WithA2uiVersion(A2uiVersion.V10)
    .WithCatalog(BasicCatalog.GetConfig(A2uiVersion.V10))
    .WithRoleDescription("You are a helpful UI assistant.")
    .WithIncludeSchema()
    .BuildSystemPrompt();
```
