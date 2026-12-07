# Surfacekraft.A2ui.Hosting.CopilotKit

**CopilotKit** runtime endpoint routing and `generative-ui-surface` envelope conventions for `Surfacekraft.A2ui.Hosting.AgUi` on ASP.NET Core.

## Features

- **`UseCopilotKit(...)`:** Configures `A2uiAguiAgentOptions` with CopilotKit's `generative-ui-surface` activity envelope and prior-surface history resolution.
- **`MapCopilotKitRuntimeEndpoints(...)`:** Maps CopilotKit Runtime v2 companion endpoints (`/info`, `/agent/{agentId}/connect`, `/agent/{agentId}/stop/{threadId}`) in ASP.NET Core minimal APIs.
- **`AddA2uiCopilotKitHosting(...)`:** Registers required AG-UI and CopilotKit hosting services in `IServiceCollection`.

## Quick Start

```csharp
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Hosting.CopilotKit;

builder.Services.AddA2uiCopilotKitHosting();

var options = new A2uiAguiAgentOptions { Catalog = catalog }
    .UseCopilotKit();

app.MapCopilotKitRuntimeEndpoints(rt => rt.RoutePrefix = "/api/copilotkit");
```
