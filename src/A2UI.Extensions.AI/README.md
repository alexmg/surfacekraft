# A2UI.Extensions.AI

[`Microsoft.Extensions.AI`](https://www.nuget.org/packages/Microsoft.Extensions.AI) (`IChatClient`) delegating middleware for **A2UI.NET**.

## Features

- **`UseA2ui(...)` Pipeline Extension:** Plugs directly into `ChatClientBuilder` to inject A2UI system prompt instructions and compile streamed or batch model responses.
- **Typed `AIContent` Output:** Emits compiled A2UI surface operations as structured `A2uiMessagesContent` / `A2uiResultContent` items alongside conversational text.
- **Automatic Validation Retry & Format Fallback:** Supports bounded compile/validation retries and automatic **Express → DirectJson** fallback (`A2uiChatClientOptions`).
- **Diagnostics:** Integrates with `A2UI.AgentSdk` OpenTelemetry activities and structured logging.

## Quick Start

```csharp
using A2UI.AgentSdk.BasicCatalog;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Processor;
using A2UI.Extensions.AI;
using Microsoft.Extensions.AI;

var generator = new A2uiGenerator([BasicCatalog.GetConfig(A2uiVersion.V10)]);

IChatClient client = new ChatClientBuilder(innerChatClient)
    .UseA2ui(new A2uiChatClientOptions
    {
        Generator = generator,
        DefaultFormat = A2uiInferenceFormat.Express,
    })
    .Build();
```
