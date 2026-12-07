# Surfacekraft.A2ui.AgentSdk

Core .NET SDK for **A2UI** (Agent-to-User Interface) covering protocol versions `v0.8`, `v0.9`, `v0.9.1`, and `v1.0`.

## Features

- **Bundled & Custom Catalogs:** Embedded A2UI specification and Basic Catalog schemas (`v0.8`–`v1.0`), custom catalog loading, schema pruning, and catalog transformers.
- **Inference Formats & Streaming:** High-performance **Express** DSL and **DirectJson** compilers, decompilers, and incremental streaming parsers (`A2uiRequestProcessor`, `ExpressFormat`, `DirectJsonFormat`).
- **Validation & Repair:** JSON Schema validation, component topology/integrity checks, recursion/path bounds, and malformed payload repair (`A2uiValidator`, `PayloadFixer`).
- **Fluent Builders & Macros:** Strongly-typed v0.9/v1.0 component builders, tree flattening, and reusable component macro expansion.
- **Skills, RPC & Diagnostics:** Agent skill generation, v1.0 bidirectional renderer/agent function call routing, and OpenTelemetry `ActivitySource` / `Meter` instrumentation (`A2uiDiagnostics`).
- **Minimal Dependencies:** Depends only on `Microsoft.Extensions.Logging.Abstractions`; targets `net10.0`.

## Quick Start

```csharp
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;

var catalogConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
var generator = new A2uiGenerator([catalogConfig]);
var capabilities = new JsonObject
{
    ["1.0"] = new JsonObject
    {
        ["supportedCatalogIds"] = new JsonArray(catalogConfig.Catalog.CatalogId),
    },
};

A2uiRequestProcessor processor = generator.CreateProcessor(capabilities);
string systemInstructions = processor.PromptSnippet;
```

## Related Packages

- `Surfacekraft.A2ui.AgentSdk.A2a` — Agent-to-Agent (A2A) extension negotiation and `A2uiDataPart` helpers.
- `Surfacekraft.A2ui.AgentSdk.AgentFramework` — Prompt builder, toolset wrapper, sub-agent surface ownership routing, and event/part converters.
- `Surfacekraft.A2ui.Extensions.AI` — `Microsoft.Extensions.AI` (`IChatClient`) delegating middleware (`UseA2ui`).
- `Surfacekraft.A2ui.Hosting.AgUi` — ASP.NET Core AG-UI progressive surface streaming host.
- `Surfacekraft.A2ui.Hosting.CopilotKit` — CopilotKit runtime endpoints and envelope conventions.
- `Surfacekraft.A2ui.SourceGenerator` — Roslyn incremental source generator for strongly-typed custom catalogs.
