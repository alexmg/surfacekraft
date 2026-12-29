# Getting Started with Surfacekraft

This guide walks you through installing **Surfacekraft** and building your first generative UI workflow—starting with the standalone SDK, adding `Microsoft.Extensions.AI` middleware, and streaming live UI surfaces from an ASP.NET Core server.

---

## Prerequisites

- **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)** (`net10.0`)
- An LLM provider compatible with `Microsoft.Extensions.AI` (such as OpenAI, Azure OpenAI, Ollama, or Anthropic) if you want an AI model to generate UI dynamically

---

## Installation

Packages are published to [NuGet.org](https://www.nuget.org/packages/Surfacekraft.A2ui.AgentSdk), so no extra NuGet source configuration is needed.

```powershell
# Core protocol SDK (zero web/AI framework lock-in)
dotnet add package Surfacekraft.A2ui.AgentSdk --prerelease

# Optional: Microsoft.Extensions.AI delegating middleware (IChatClient)
dotnet add package Surfacekraft.A2ui.Extensions.AI --prerelease

# Optional: ASP.NET Core AG-UI progressive streaming host
dotnet add package Surfacekraft.A2ui.Hosting.AgUi --prerelease

# Optional: CopilotKit Runtime v2 endpoints & envelope conventions
dotnet add package Surfacekraft.A2ui.Hosting.CopilotKit --prerelease

# Optional: Compile-time C# builder generator for custom catalog JSON files
dotnet add package Surfacekraft.A2ui.SourceGenerator --prerelease

# Optional: Transport-neutral Open Intelligent UI / MCP Apps middleware & shared delta plugins
dotnet add package Surfacekraft.Abstractions --prerelease
dotnet add package Surfacekraft.IntelligentUi --prerelease
dotnet add package Surfacekraft.IntelligentUi.Hosting.AgUi --prerelease
dotnet add package Surfacekraft.McpApps --prerelease
dotnet add package Surfacekraft.McpApps.Hosting.AgUi --prerelease
```

> [!TIP]
> Working from a local clone of this repository? You can pack all libraries locally into a folder feed:
> ```powershell
> ./scripts/Update-A2uiSubmodule.ps1 -SkipRemoteUpdate
> dotnet pack Surfacekraft.slnx -c Release -o ./artifacts/packages
> ```

---

## Quickstart 1: Parse & Stream A2UI in a Console App (`Surfacekraft.A2ui.AgentSdk`)

At the core of `Surfacekraft.A2ui.AgentSdk` are two types:

1. **`A2uiGenerator`** *(application-scoped)*: Holds your registered component catalogs and optional few-shot examples.
2. **`A2uiRequestProcessor`** *(request-scoped)*: Negotiates the active catalog(s) against a client renderer's capabilities, generates the LLM system prompt snippet, and compiles complete or streamed LLM responses into validated A2UI JSON messages.

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;

// 1. Register the bundled A2UI v1.0 Basic Catalog once at startup
CatalogConfig basicCatalog = BasicCatalog.GetConfig(A2uiVersion.V10);
var generator = new A2uiGenerator([basicCatalog]);

// 2. Negotiate capabilities for an incoming client request
var rendererCapabilities = new JsonObject
{
    ["1.0"] = new JsonObject
    {
        ["supportedCatalogIds"] = new JsonArray(basicCatalog.Catalog.CatalogId),
    },
};

A2uiRequestProcessor processor = generator.CreateProcessor(rendererCapabilities);

// 3. Include processor.PromptSnippet in your LLM system instructions.
//    By default, A2uiGenerator uses the compact Express DSL (<a2ui>...</a2ui>).
string systemInstructions = $"""
    You are a helpful travel assistant. Build clean, interactive summaries.

    {processor.PromptSnippet}
    """;

// 4. Parse a complete LLM response (or stream chunks via processor.OpenStream())
string simulatedModelReply = """
    Here is your trip summary:
    <a2ui>
    surface("trip-summary")
    $/trip/destination = "Kyoto, Japan"
    $/trip/dates = "Oct 12 – Oct 19"

    root = Card(
      Column([
        Text($/trip/destination),
        Text($/trip/dates, variant="caption"),
        Divider(),
        Button(Text("Confirm itinerary"), action=Event("confirm_trip"))
      ])
    )
    </a2ui>
    Let me know if you want to adjust your dates!
    """;

IReadOnlyList<ResponsePart> parts = processor.ParseResponse(simulatedModelReply);

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
foreach (ResponsePart part in parts)
{
    switch (part)
    {
        case TextPart text when !string.IsNullOrWhiteSpace(text.Text):
            Console.WriteLine($"[Assistant Text] {text.Text.Trim()}");
            break;

        case A2uiPart ui:
            Console.WriteLine($"[Compiled A2UI Operations ({ui.A2ui.Count} messages)]");
            foreach (JsonObject message in ui.A2ui)
            {
                Console.WriteLine(message.ToJsonString(jsonOptions));
            }
            break;
    }
}
```

### Streaming Token-by-Token

When streaming tokens from an LLM, open a `ResponseStream` with `processor.OpenStream()`. It separates conversational text from `<a2ui>` blocks and emits validated A2UI messages incrementally as each statement finishes:

```csharp
var stream = processor.OpenStream();

await foreach (string tokenChunk in ReadModelChunksAsync())
{
    foreach (StreamPart part in stream.Append(tokenChunk))
    {
        if (part is TextPart text)
        {
            Console.Write(text.Text);
        }
        else if (part is A2uiPart ui)
        {
            // Forward incremental createSurface / updateComponents / updateDataModel messages
            await SendOperationsToClientAsync(ui.A2ui);
        }
    }
}

// Flush any trailing text or verify that open <a2ui> blocks closed cleanly
foreach (StreamPart part in stream.FinalizeStream())
{
    if (part is TextPart trailingText)
    {
        Console.Write(trailingText.Text);
    }
}
```

---

## Quickstart 2: `Microsoft.Extensions.AI` Pipeline (`Surfacekraft.A2ui.Extensions.AI`)

Instead of wiring prompt snippets, streaming parsers, and error recovery manually, add `Surfacekraft.A2ui.Extensions.AI` to any `IChatClient` pipeline via `.UseA2ui(...)`.

`A2uiChatClient` automatically:
1. Injects the negotiated catalog prompt snippet into the system prompt.
2. Streams conversational `TextContent` alongside compiled `A2uiMessagesContent` items.
3. Retries with corrective error feedback if the model produces invalid component references or schema violations.
4. Falls back from **Express DSL** to **DirectJson** automatically if Express retries are exhausted.

```csharp
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.Extensions.AI;
using Microsoft.Extensions.AI;
using OpenAI;

var generator = new A2uiGenerator([BasicCatalog.GetConfig(A2uiVersion.V10)]);

IChatClient innerClient = new OpenAIClient(Environment.GetEnvironmentVariable("OPENAI_API_KEY")!)
    .GetChatClient("gpt-4.1")
    .AsIChatClient();

IChatClient chatClient = new ChatClientBuilder(innerClient)
    .UseA2ui(new A2uiChatClientOptions
    {
        Generator = generator,
        DefaultFormat = A2uiInferenceFormat.Express,
        MaxCompileRetries = 1,
        EnableExpressToDirectJsonFallback = true,
    })
    .Build();

var messages = new List<ChatMessage>
{
    new(ChatRole.System, "You are a personal finance assistant."),
    new(ChatRole.User, "Create a monthly budget breakdown card with housing, food, and savings."),
};

await foreach (ChatResponseUpdate update in chatClient.GetStreamingResponseAsync(messages))
{
    // Conversational text outside <a2ui>...</a2ui>
    if (!string.IsNullOrEmpty(update.Text))
    {
        Console.Write(update.Text);
    }

    // Progressively compiled A2UI JSON operations
    foreach (var a2uiOp in update.GetA2uiMessages())
    {
        Console.WriteLine($"\n[A2UI Operation] {a2uiOp.ToJsonString()}");
    }

    // Final summary at the end of the turn
    if (update.GetA2uiResult() is { } result)
    {
        Console.WriteLine(
            $"\nCompleted surface '{result.SurfaceId}' via {result.Format} " +
            $"(attempts={result.Attempts}, fallback={result.UsedFallback}, totalMs={result.TotalMs}).");
    }
}
```

---

## Quickstart 3: Stream Live Surfaces from ASP.NET Core (`Surfacekraft.A2ui.Hosting.AgUi`)

To serve a live web frontend using the [AG-UI protocol](https://docs.ag-ui.com/), use `Surfacekraft.A2ui.Hosting.AgUi`. It wraps `A2uiChatClient` inside a Microsoft Agent Framework `AIAgent` (`A2uiAguiAgent`) that emits `ACTIVITY_SNAPSHOT` and RFC 6902 `ACTIVITY_DELTA` events over Server-Sent Events (SSE) and automatically reconstructs prior surfaces from conversation history for follow-up edits.

```csharp
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using OpenAI;

var builder = WebApplication.CreateBuilder(args);

// 1. Register AG-UI server services and ActiveRunRegistry
builder.Services.AddA2uiAguiHosting();

// 2. Register your underlying IChatClient
builder.Services.AddSingleton<IChatClient>(_ =>
    new OpenAIClient(builder.Configuration["OPENAI_API_KEY"]!)
        .GetChatClient(builder.Configuration["OPENAI_MODEL"] ?? "gpt-4.1")
        .AsIChatClient());

// 3. Register A2uiAguiAgent with the v1.0 Basic Catalog
builder.Services.AddSingleton(sp =>
{
    var catalogConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
    var generator = new A2uiGenerator([catalogConfig]);
    var options = new A2uiAguiAgentOptions
    {
        Name = "default",
        Catalog = catalogConfig.Catalog,
        ChatClientOptions = new A2uiChatClientOptions
        {
            Generator = generator,
        },
        Envelope = new A2uiSurfaceEnvelopeOptions
        {
            // Default is "operations"; set "a2ui_operations" if using upstream @ag-ui/a2ui-renderer
            OperationsPropertyName = "operations",
        },
    };

    return new A2uiAguiAgent(
        sp.GetRequiredService<IChatClient>(),
        options,
        sp.GetRequiredService<ActiveRunRegistry>(),
        sp.GetService<ILoggerFactory>());
});

var app = builder.Build();

// Preserve incoming "role": "activity" surface snapshots across multi-turn AG-UI requests
app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");

// Map the AG-UI streaming SSE endpoint
app.MapAGUIServer(
    "/api/agui/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());

app.Run();
```

> [!NOTE]
> Building with **CopilotKit v2**? Add `Surfacekraft.A2ui.Hosting.CopilotKit`, call `.UseCopilotKit()` on `A2uiAguiAgentOptions`, and map `app.MapCopilotKitRuntimeEndpoints()`. See [ASP.NET Core Hosting: AG-UI & CopilotKit](./hosting-agui-and-copilotkit.md) for the complete setup.

---

## Getting Started Samples

Prefer to run small, self-contained projects right away? [`samples/getting-started/`](../samples/getting-started/README.md) includes nine standalone `.NET 10` apps (no Node.js, `pnpm`, Aspire, or Glider MCP required):

| Sample | Concept | LLM Required |
| --- | --- | --- |
| [`01-HelloA2ui`](../samples/getting-started/01-HelloA2ui) | Offline `ParseResponse` and `OpenStream` | No |
| [`02-FluentBuilders`](../samples/getting-started/02-FluentBuilders) | `Builder.V10` tree authoring, validation & round-trip | No |
| [`03-CustomCatalogSourceGen`](../samples/getting-started/03-CustomCatalogSourceGen) | Custom `catalog.json` compiled with `SourceGenerator` | No |
| [`04-ChatClientMiddleware`](../samples/getting-started/04-ChatClientMiddleware) | `IChatClient` + `.UseA2ui(...)` streaming & fallback | Yes (or Ollama) |
| [`05-CustomMacrosAndPruning`](../samples/getting-started/05-CustomMacrosAndPruning) | `ComponentPruningTransformer` + `MacroExpander` | Yes (or Ollama) |
| [`06-AgUiServer`](../samples/getting-started/06-AgUiServer) | Minimal ASP.NET Core AG-UI SSE host + vanilla UI | Optional *(demo offline)* |
| [`07-IntelligentUiServer`](../samples/getting-started/07-IntelligentUiServer) | Hybrid Open Intelligent UI host (Text + A2UI + widgets), host functions & `/info` | Yes (or Ollama) |
| [`08-McpAppsServer`](../samples/getting-started/08-McpAppsServer) | Standalone SEP-1865 MCP Apps server (`ui://` resources + read/write/destructive tools) | No |
| [`09-MultiRailChatClient`](../samples/getting-started/09-MultiRailChatClient) | Pure `IChatClient` console composing `.UseA2ui()`, `.UseIntelligentUi()`, and `.UseMcpApps()` | No |

---

## Try the Interactive Playground

The repository includes a full-featured **Surfacekraft Playground** in `samples/Surfacekraft.A2ui.Playground` with a .NET 10 AG-UI backend, a Next.js A2UI 1.0 renderer, live Express/JSON/C# inspection tabs, OpenTelemetry pipeline spans, a runtime **Model providers** manager, and a switchable **Code Analyzer** catalog powered by Roslyn MCP tools.

Configure your initial OpenAI-compatible provider via environment variables or AppHost user secrets (`OPENAI_ENDPOINT`, `OPENAI_API_KEY`, `OPENAI_MODEL`, and optional `OPENAI_API_MODE` = `chat` \| `responses`), then launch with .NET Aspire:

```powershell
# Recommended: launch backend + Next.js frontend + Aspire dashboard together
aspire run
```

Or build the static frontend once with `pnpm` and run the .NET host standalone:

```powershell
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp install
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp build:static
dotnet run -c Release --project samples/Surfacekraft.A2ui.Playground/Surfacekraft.A2ui.Playground.csproj
```

Once running, open **Design → Model providers** (or **Manage providers…** in the composer model picker) to add OpenAI, Azure AI Foundry, OpenRouter, or local Ollama/LM Studio/vLLM endpoints at runtime, test connectivity, or toggle `chat` vs stateless `responses` mode. See **[Interactive Playground & Model Providers](./playground-and-providers.md)** for full details on `Providers:Profiles` seeding in `appsettings.json`, Azure Foundry base URLs, `${ENV_VAR}` expansion, and `playground-providers.json` persistence.

---

## Next Steps

- Compare **A2UI**, **Open Intelligent UI**, and **MCP Apps** side by side in **[Supported Protocols](./supported-protocols.md)**.
- Stream bespoke sandboxed HTML/CSS/SVG/JS widgets with **[Open Intelligent UI](./intelligent-ui.md)**.
- Author or bridge deterministic `ui://` mini-apps with **[MCP Apps](./mcp-apps.md)**.
- Configure single or multiple LLM providers and launch modes in **[Interactive Playground & Model Providers](./playground-and-providers.md)**.
- Learn how Surfaces, flat component graphs, data bindings, and the **Express DSL** work in **[Core Concepts & Inference Formats](./concepts-and-formats.md)**.
- Customize schemas, validate state across turns, or create server-side composite components in **[Catalogs, Validation & Macros](./catalogs-and-validation.md)**.
- Generate C# builders from your own `catalog.json` in **[Fluent C# Builders & Source Generator](./builders-and-source-generator.md)**.
