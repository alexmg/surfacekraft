# Surfacekraft.A2ui.Hosting.AgUi

ASP.NET Core **AG-UI** hosting integration for **Surfacekraft**, built on `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore`.

## Features

- **Progressive Surface Streaming:** Wraps A2UI 1.0 surface operations in AG-UI `ACTIVITY_SNAPSHOT` and `ACTIVITY_DELTA` RFC 6902 JSON Patch events via `A2uiAguiAgent` and `A2uiSurfaceEmitter`.
- **Configurable Activity Envelope:** Customize activity types and the operations array property name (`A2uiSurfaceEnvelopeOptions.OperationsPropertyName`, e.g., `"operations"` or `"a2ui_operations"`).
- **Blueprint Pending-Child Frames:** Synthesizes progressive placeholder frames during streaming before child components finish arriving.
- **Multi-Turn Surface Editing & Express Endpoints:** Extracts prior surfaces from AG-UI conversation history and exposes `/api/express` decompilation endpoints (`MapA2uiExpressEndpoint`).

## Quick Start

```csharp
using Surfacekraft.A2ui.Hosting.AgUi;

builder.Services.AddA2uiAguiHosting();

var agentOptions = new A2uiAguiAgentOptions
{
    Catalog = catalog,
    Envelope = new A2uiSurfaceEnvelopeOptions
    {
        OperationsPropertyName = "a2ui_operations",
    },
};
```
