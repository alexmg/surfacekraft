# `Microsoft.Extensions.AI` Middleware (`Surfacekraft.A2ui.Extensions.AI`)

`Surfacekraft.A2ui.Extensions.AI` provides `A2uiChatClient`, a `DelegatingChatClient` middleware that plugs into any [`Microsoft.Extensions.AI`](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai) `ChatClientBuilder` pipeline via `.UseA2ui(...)`.

It handles prompt snippet injection, streaming `<a2ui>` / `<a2ui-json>` compilation, validation retries, **Express → DirectJson** format fallback, and server-side macro expansion—while preserving standard `IChatClient` semantics for tool calling and telemetry.

---

## Pipeline Registration & Middleware Ordering

When combining `.UseA2ui(...)` with function calling (`.UseFunctionInvocation()`) and OpenTelemetry (`.UseOpenTelemetry()`), place `.UseA2ui(...)` **outside** `UseFunctionInvocation` so tool-calling loops complete inside a single A2UI attempt before the final UI response is compiled and validated:

```csharp
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.Extensions.AI;
using Microsoft.Extensions.AI;

var generator = new A2uiGenerator([BasicCatalog.GetConfig(A2uiVersion.V10)]);

IChatClient chatClient = innerModelClient
    .AsBuilder()
    .UseA2ui(generator, options =>
    {
        options.DefaultFormat = A2uiInferenceFormat.Express;
        options.MaxCompileRetries = 1;
        options.EnableExpressToDirectJsonFallback = true;
        options.RequireComponents = true;
    })
    .UseOpenTelemetry(loggerFactory: loggerFactory)
    .UseFunctionInvocation(loggerFactory: loggerFactory)
    .Build(serviceProvider);
```

> [!TIP]
> If `A2uiGenerator` (and optionally `A2uiChatClientOptions` or `ILoggerFactory`) is registered in your `IServiceCollection`, you can simply call `.UseA2ui()` with no arguments and `ChatClientBuilder.Build(serviceProvider)` will resolve them from Dependency Injection automatically.

---

## How Retry & Format Fallback Work

```mermaid
flowchart LR
    Req["Incoming ChatMessages"] --> E1["Express Attempt 1"]
    E1 -->|Valid UI| Out["Emit A2uiMessagesContent + A2uiResultContent"]
    E1 -->|Compile or Validation Error| E2["Corrective Retry (Express Attempt 2)"]
    E2 -->|Valid UI| Out
    E2 -->|Exhausted & Fallback Enabled| J1["Switch Prompt to DirectJson"]
    J1 -->|Valid UI| Out
    J1 -->|Exhausted| Fail["Emit Failed A2uiResultContent"]
```

1. **Primary Attempt (`DefaultFormat = Express`):** `A2uiChatClient` injects the negotiated Express prompt snippet into the system message and streams the model's output through `A2uiRequestProcessor.OpenStream(...)`.
2. **Bounded Compile/Validation Retries (`MaxCompileRetries`):** If a block fails grammar compilation, violates catalog JSON Schema, omits required components (`RequireComponents = true`), or leaves an unclosed `<a2ui>` tag, `A2uiChatClient` appends a corrective prompt containing the exact validation error and retries up to `MaxCompileRetries` times.
3. **Automatic Express → DirectJson Fallback (`EnableExpressToDirectJsonFallback`):** If Express still fails (for instance, on smaller or less instruction-tuned models), `A2uiChatClient` automatically rebuilds the processor with `DirectJsonFormatFactory`, swaps the system prompt to pruned JSON Schema instructions, and runs the DirectJson pipeline.

---

## Consuming Batch & Streaming Responses

### Batch (`GetResponseAsync`)

Use the `GetA2uiMessages()` and `GetA2uiResult()` extension methods on `ChatResponse`:

```csharp
ChatResponse response = await chatClient.GetResponseAsync(
    "Build a flight search form from Sydney to Tokyo.");

// Conversational assistant text (with <a2ui>...</a2ui> blocks cleanly stripped)
Console.WriteLine(response.Text);

// Structured execution summary
A2uiChatResult? result = response.GetA2uiResult();
if (result is { Succeeded: true })
{
    foreach (var operation in response.GetA2uiMessages())
    {
        Console.WriteLine(operation.ToJsonString());
    }
}
else
{
    Console.Error.WriteLine($"UI generation failed: {result?.ErrorMessage}");
}
```

### Streaming (`GetStreamingResponseAsync`)

During streaming, `A2uiChatClient` emits typed `AIContent` items inside `ChatResponseUpdate.Contents`:

| `AIContent` Type | When Emitted | Key Properties |
|---|---|---|
| `TextContent` | Conversational text outside `<a2ui>` / `<a2ui-json>` blocks | `Text` |
| `A2uiMessagesContent` | Progressively as each A2UI statement or component compiles | `Messages`, `RawMessages`, `SurfaceId`, `Format`, `Attempt`, `IsFallback` |
| `A2uiLifecycleContent` | Milestone transitions when `EmitLifecycleEvents = true` (default) | `Stage` (`AttemptStarted`, `FirstToken`, `ValidationFailed`, `FallbackToDirectJson`, `Completed`, `Failed`), `FirstTokenMs`, `WillRetry`, `ErrorMessage` |
| `A2uiRawDeltaContent` | Raw model token chunks when `EmitRawTextDeltas = true` | `Delta`, `Format`, `SurfaceId`, `Attempt` |
| `A2uiResultContent` | Final update of the stream | `Result` (`A2uiChatResult` with `Succeeded`, `Messages`, `Attempts`, `RetryCount`, `UsedFallback`, `FirstTokenMs`, `TotalMs`) |

```csharp
await foreach (ChatResponseUpdate update in chatClient.GetStreamingResponseAsync(messages))
{
    foreach (AIContent item in update.Contents)
    {
        switch (item)
        {
            case TextContent text:
                Console.Write(text.Text);
                break;

            case A2uiLifecycleContent { Stage: A2uiLifecycleStage.ValidationFailed, WillRetry: true } lc:
                Console.WriteLine($"\n[Retrying attempt {lc.Attempt}: {lc.ErrorMessage}]");
                break;

            case A2uiMessagesContent ui:
                await DispatchOperationsAsync(ui.SurfaceId, ui.Messages);
                break;

            case A2uiResultContent final:
                Console.WriteLine($"\n[Done in {final.Result.TotalMs} ms]");
                break;
        }
    }
}
```

---

## Per-Request Overrides (`ChatOptions.WithA2ui`)

Override target `SurfaceId`, `Format`, `RendererCapabilities`, multi-turn `RendererState`, retry counts, or `RequireComponents` for an individual call without mutating the shared `A2uiChatClientOptions`:

```csharp
var chatOptions = new ChatOptions()
    .WithA2ui(req =>
    {
        req.SurfaceId = "cart-drawer";
        req.RendererState = sessionRendererState; // validate incremental updates against prior turns
        req.Format = A2uiInferenceFormat.Express;
        req.MaxCompileRetries = 2;
        req.EmitRawTextDeltas = true;
    });

var response = await chatClient.GetResponseAsync(messages, chatOptions);
```

---

## Customizing Prompts, Macros & Post-Processing

`A2uiChatClientOptions` provides clean extension hooks for production customization:

- **`MacroExpander`:** Automatically expands server-side `MacroDefinition` components into transport primitives before `A2uiMessagesContent` is emitted (`RawMessages` retains the pre-expansion macro JSON).
- **`MessagePostProcessor`:** Inspect or transform compiled `IReadOnlyList<JsonObject>` messages (for example, stamping surface metadata or rewriting asset URLs).
- **`SystemPromptBuilder`:** Customize how `A2uiPromptContext.PromptSnippet` and `SurfaceId` are merged with your existing system instructions.
- **`RetryPromptBuilder`:** Customize the corrective user message appended after a failed attempt (`A2uiRetryPromptContext`).
- **`AttemptMessagesTransformer`:** Adapt conversation history when switching formats during an Express → DirectJson fallback (`ctx.IsFallback == true`).
- **`ProcessorFactory`:** Dynamically construct `A2uiRequestProcessor` per request/attempt (for example, when switching catalogs per tenant or route).

---

## Companion `Microsoft.Extensions.AI` Middleware for Intelligent UI & MCP Apps

All three UI protocols share the exact same transport-neutral `DelegatingChatClient` pattern with zero ASP.NET Core dependencies:

| Middleware | Package | Typed Streaming `AIContent` Items |
| --- | --- | --- |
| `.UseA2ui(...)` | `Surfacekraft.A2ui.Extensions.AI` | `A2uiMessagesContent`, `A2uiLifecycleContent`, `A2uiRawDeltaContent`, `A2uiResultContent` |
| `.UseIntelligentUi(...)` | `Surfacekraft.IntelligentUi` | `IntelligentUiDeltaContent`, `IntelligentUiPayloadContent`, `IntelligentUiValidationContent` |
| `.UseMcpApps(...)` | `Surfacekraft.McpApps` | `McpAppToolInputPartialContent`, `McpAppLaunchContent`, `McpAppResultContent` |

Register custom streaming tool-argument delta adapters for any LLM SDK (Anthropic, Google Gemini, AWS Bedrock, or custom providers) once via `Surfacekraft.Abstractions` (`ToolArgsDeltaExtractorBuilder` / `AddSurfacekraftToolArgsDeltaExtractor(...)`) to power live streaming in both `.UseIntelligentUi()` and `.UseMcpApps()`. See [`samples/getting-started/09-MultiRailChatClient`](../samples/getting-started/09-MultiRailChatClient) for a complete console example.
