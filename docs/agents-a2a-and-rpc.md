# Agent Orchestration, A2A, Skills & Bidirectional RPC

Beyond single-agent chat streaming, **Surfacekraft** supports multi-agent orchestration (`Surfacekraft.A2ui.AgentSdk.AgentFramework`), Agent-to-Agent (**A2A**) capability negotiation (`Surfacekraft.A2ui.AgentSdk.A2a`), portable `SKILL.md` generation (`Surfacekraft.A2ui.AgentSdk.Skill`), and A2UI `v1.0` bidirectional function calls (`Surfacekraft.A2ui.AgentSdk.Rpc`).

---

## Agent Orchestration (`Surfacekraft.A2ui.AgentSdk.AgentFramework`)

### 1. Fluent System Prompts (`A2uiAgentBuilder`)

When building custom agent loops or tool-driven workflows, `A2uiAgentBuilder` composes role, workflow, UI instructions, schema modifiers, component/message pruning, and validated examples into a single system prompt:

```csharp
using Surfacekraft.A2ui.AgentSdk.AgentFramework;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;

string systemPrompt = new A2uiAgentBuilder()
    .WithA2uiVersion(A2uiVersion.V10)
    .WithCatalog(BasicCatalog.GetConfig(A2uiVersion.V10))
    .WithRoleDescription("You are an enterprise IT helpdesk assistant.")
    .WithWorkflowDescription("Collect ticket details before submitting a hardware request.")
    .WithAllowedComponents(["Card", "Column", "Row", "Text", "TextField", "ChoicePicker", "Button"])
    .WithIncludeSchema()
    .BuildSystemPrompt();
```

### 1b. Multi-Rail Agent Builder & Subagent Map (`SurfacekraftAgentBuilder`, `SurfacekraftSubagentMap`)

When an Agent Framework host combines A2UI, Open Intelligent UI, and MCP Apps together, use `SurfacekraftAgentBuilder` to compose a single multi-rail system prompt and combined A2A AgentCard extension list, and `SurfacekraftSubagentMap` to route client events and prevent ID collisions across A2UI surfaces, Intelligent UI widgets, and MCP App instances:

```csharp
using Surfacekraft.A2ui.AgentSdk.AgentFramework;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;

var builder = new SurfacekraftAgentBuilder()
    .WithA2ui(a2ui => a2ui
        .WithA2uiVersion(A2uiVersion.V10)
        .WithCatalog(BasicCatalog.GetConfig(A2uiVersion.V10))
        .WithRoleDescription("You are a multi-rail Surfacekraft assistant."))
    .WithIntelligentUi(hostFunctions: ["getQuote"])
    .WithMcpApps(toolHints: ["open_feature_flags_console"]);

string prompt = builder.BuildSystemPrompt();
var a2aExtensions = builder.BuildA2aExtensions(); // A2UI + Intelligent UI + MCP Apps
```

`WithPresentationRouter(IPresentationRouter)` stores the router that picks Text, A2UI, Intelligent UI, or MCP Apps per turn; read it back from `builder.PresentationRouter` when constructing the hybrid `IntelligentUiAguiAgent`, so prompt and routing configuration live in one builder.

### 2. Tool-Based UI Emission (`SendA2uiToClientToolset`)

If your agent architecture emits UI via an explicit LLM tool call rather than inline `<a2ui>` text blocks, `SendA2uiToClientToolset` provides the standard `send_a2ui_json_to_client` tool handler with automatic `PayloadFixer` repair and catalog schema validation:

```csharp
using Surfacekraft.A2ui.AgentSdk.AgentFramework;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;

var catalog = BasicCatalog.GetCatalog(A2uiVersion.V10);

var toolset = new SendA2uiToClientToolset(
    a2uiEnabled: _ => true,
    a2uiCatalog: _ => catalog,
    a2uiExamples: _ => string.Empty);

// Execute when the LLM invokes "send_a2ui_json_to_client"
IReadOnlyDictionary<string, object> toolResult = toolset.SendA2uiJsonToClient(rawToolArgumentJson);

// Convert validated tool output into transport-ready A2uiDataPart items
var dataParts = ToolToPartConverter.ConvertFromToolResultParts(toolResult, A2uiVersion.V10);
```

### 3. Multi-Agent Surface Ownership (`A2uiSubagentMap`)

In a multi-agent coordinator system where specialized sub-agents (e.g., `"flights_agent"` and `"hotels_agent"`) share one user session, `A2uiSubagentMap` tracks which sub-agent owns each `surfaceId`:

- **Ownership registration & conflict prevention:** `UpdateFromServerEvent(message, author, state)` records the sub-agent that created a surface (`createSurface` / `beginRendering`), removes ownership on `deleteSurface`, and throws `SurfaceIdAlreadyExistsError` if another sub-agent tries to overwrite a surface ID it does not own.
- **Action & error routing:** `GetSubagentNameForClientEvent(a2aPart, state)` inspects incoming client `action` or `error` payloads and returns the owning sub-agent name so your router dispatches button clicks to the right specialist agent.
- **Data-model privacy/scoping:** `StripUnownedSurfacesFromDataModel(subagentName, clientDataModel, state)` filters client data-model snapshots so each sub-agent only sees state for surfaces it owns.

```csharp
using Surfacekraft.A2ui.AgentSdk.AgentFramework;

var sessionState = new Dictionary<string, object?>();

// Record ownership when sub-agent "flights_agent" creates surface "flight-picker"
A2uiSubagentMap.UpdateFromServerEvent(createSurfaceMessage, author: "flights_agent", sessionState);

// Later, route an incoming client button-click event back to "flights_agent"
string? targetAgent = A2uiSubagentMap.GetSubagentNameForClientEvent(incomingClientPart, sessionState);
```

### 4. Streaming & Event Part Converters

Convert raw text chunks or framework-specific agent events into `A2uiDataPart` instances using `TextToPartConverter` and `EventToPartConverter<TEvent>`:

```csharp
var converter = new EventToPartConverter<MyAgentEvent>(
    textEventExtractor: ( MyAgentEvent evt, out string text ) =>
    {
        text = evt.TextDelta ?? string.Empty;
        return evt.TextDelta is not null;
    },
    catalog: catalog,
    version: A2uiVersion.V10,
    textMode: EventTextMode.StreamingChunk);

await foreach (var converted in converter.ConvertAsync(agentEventStream))
{
    foreach (var part in converted.Parts)
    {
        await ForwardA2uiDataPartAsync(part);
    }
}
```

---

## Agent-to-Agent Protocol (`Surfacekraft.A2ui.AgentSdk.A2a`)

`Surfacekraft.A2ui.AgentSdk.A2a` implements capability advertisement, semantic version negotiation, and `A2uiDataPart` MIME metadata for [A2A](https://google.github.io/A2A/) agent cards and messages:

- **MIME types:** Automatically selects `"application/a2ui+json"` for `v0.9.1` and `v1.0` (`A2uiA2a.A2uiMimeType`) and `"application/json+a2ui"` for legacy `v0.8` / `v0.9` (`A2uiA2a.LegacyA2uiMimeType`).
- **Extension advertisement:** `A2uiA2a.GetA2uiAgentExtension(...)` builds the `https://a2ui.org/a2a-extension/a2ui/v1.0` descriptor with `supportedCatalogIds` and `acceptsInlineCatalogs`.
- **Version negotiation:** `A2uiA2a.TryActivate(requestedUris, advertisedUris)` selects the highest mutually supported A2UI extension URI.

```csharp
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;

// 1. Advertise v1.0 support in your A2A AgentCard
A2uiAgentExtension extension = A2uiA2a.GetA2uiAgentExtension(
    A2uiVersion.V10,
    acceptsInlineCatalogs: false,
    supportedCatalogIds: ["https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"]);

// 2. Negotiate highest mutually supported version with a peer/client
var (activatedUri, negotiatedVersion) = A2uiA2a.TryActivate(
    requested: clientExtensionUris,
    advertised: [extension.Uri]);

// 3. Wrap compiled A2UI JSON messages as A2A DataParts
A2uiDataPart part = A2uiA2a.CreateA2uiPart(compiledMessage, negotiatedVersion ?? A2uiVersion.V10);
bool isUi = A2uiA2a.IsA2uiPart(part); // true

// 4. Advertise & exchange Open Intelligent UI and MCP Apps over A2A
A2uiAgentExtension iuiExt = IntelligentUiA2a.GetAgentExtension(hostFunctionNames: ["getQuote"]);
IntelligentUiDataPart widgetPart = IntelligentUiA2a.CreatePart(widgetPayloadJson, widgetId: "widget-1");

A2uiAgentExtension mcpExt = McpAppsA2a.GetAgentExtension();
McpAppDataPart appPart = McpAppsA2a.CreatePart(mcpAppPayloadJson, appId: "app-1");
```

---

## A2UI v1.0 Bidirectional RPC (`Surfacekraft.A2ui.AgentSdk.Rpc`)

A2UI `v1.0` introduces structured, schema-validated RPC in **both directions**:
1. **Renderer → Agent (`callAgentFunction`):** Interactive UI components invoke backend C# handlers directly (for example, live autocomplete, tax calculation, or validation checks) without triggering a full LLM turn.
2. **Agent → Renderer (`callRendererFunction`):** Your .NET agent invokes client-side functions exposed by the renderer (such as reading viewport dimensions, copying to clipboard, or requesting geolocation) and awaits the typed JSON response.

### Handling Renderer → Agent Calls (`AgentFunction` & `RendererToAgentMessageProcessor`)

Attach `AgentFunction` handlers to a `v1.0` catalog using `A2uiCatalog.FromJson(..., agentFunctions: ...)` or `catalog.CopyWith(agentFunctions: ...)`, then process inbound renderer messages with `RendererToAgentMessageProcessor`:

```csharp
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Rpc;
using Surfacekraft.A2ui.AgentSdk.Schema;

// 1. Define a server-side AgentFunction handler
var lookupZip = new AgentFunction(
    name: "lookupPostalCode",
    returnType: "string",
    schema: JsonNode.Parse("""
    {
      "type": "object",
      "properties": {
        "args": {
          "type": "object",
          "properties": { "zip": { "type": "string" } },
          "required": ["zip"]
        }
      }
    }
    """)!.AsObject(),
    handler: async (args, context, ct) =>
    {
        string zip = args["zip"]!.GetValue<string>();
        return JsonValue.Create(zip == "10001" ? "New York, NY" : "Unknown");
    });

A2uiCatalog catalogWithRpc = v10Catalog.CopyWith(agentFunctions: [lookupZip]);

// 2. Route incoming renderer messages (callAgentFunction, action, error, rendererFunctionResponse)
var messageProcessor = new RendererToAgentMessageProcessor(
    catalogs: [catalogWithRpc],
    onAction: async (actionBody, ct) =>
    {
        Console.WriteLine($"User triggered action: {actionBody["name"]}");
        return true;
    },
    onError: (errorBody, _) =>
    {
        Console.Error.WriteLine($"Renderer reported error: {errorBody}");
        return Task.FromResult(true);
    });

ProcessResult result = await messageProcessor.ProcessAsync(incomingRendererJson, cancellationToken);
foreach (JsonObject reply in result.Replies)
{
    // Sends the validated agentFunctionResponse back to the client
    await SendToRendererAsync(reply, cancellationToken);
}
```

### Calling Client Functions from .NET (`RendererFunctionCalls`)

Use `RendererFunctionCalls` to send `callRendererFunction` envelopes, track pending call IDs with automatic timeouts, and correlate incoming `rendererFunctionResponse` messages:

```csharp
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Rpc;

using var rendererCalls = new RendererFunctionCalls(
    send: (msg, ct) => SendToRendererAsync(msg, ct),
    catalogs: [customV10Catalog],
    defaultTimeout: TimeSpan.FromSeconds(15));

// Wire rendererFunctionResponse messages from RendererToAgentMessageProcessor into rendererCalls:
// onRendererFunctionResponse: (body, _) => Task.FromResult(
//     rendererCalls.HandleResponse(new JsonObject { ["version"] = "1.0", ["rendererFunctionResponse"] = body.DeepClone() }))

JsonNode? clipboardResult = await rendererCalls.CallAsync(
    name: "readSelection",
    catalogId: customV10Catalog.CatalogId,
    args: new JsonObject { ["trim"] = true },
    surfaceId: "editor-surface",
    cancellationToken: cancellationToken);
```

---

## Generating Portable Agent Skills (`Surfacekraft.A2ui.AgentSdk.Skill`)

If you use skill-based agents (agents that dynamically load `SKILL.md` files with YAML frontmatter on demand rather than keeping every catalog schema in the base system prompt), `SkillGenerator` compiles any `InferenceFormat` and catalog set into ready-to-use skills:

```csharp
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Skill;

var catalog = BasicCatalog.GetCatalog(A2uiVersion.V10);
var format = new ExpressFormatFactory().CreateFormat([catalog]);
var skillGen = new SkillGenerator(format);

// Option A: Single self-contained SKILL.md (rules + catalog signatures + examples)
Skill monolithicSkill = skillGen.GenerateSkill(name: "a2ui");
string markdown = monolithicSkill.ToMarkdown();

// Option B: Modular SkillSet ("a2ui-core/SKILL.md" + one "<catalog>/SKILL.md" per catalog)
SkillSet skillSet = skillGen.GenerateSkillSet([catalog]);
skillSet.ExportToDirectory("./.agents/skills");
```
