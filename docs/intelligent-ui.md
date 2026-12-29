# Open Intelligent UI

**Packages:** `Surfacekraft.IntelligentUi` · `Surfacekraft.IntelligentUi.Hosting.AgUi`

Open Intelligent UI is split cleanly into two layered packages matching Surfacekraft's A2UI layout:

- **`Surfacekraft.IntelligentUi`** (transport-neutral `Microsoft.Extensions.AI`, zero ASP.NET Core) — `.UseIntelligentUi(...)` (`IntelligentUiChatClient`), `IntelligentUiArgsParser`, `IntelligentUiValidator` (`IUI001`–`IUI007`), `IntelligentUiCspOptions` / `IntelligentUiCspBuilder`, `IntelligentUiHostFunctionRegistry`, `IntelligentUiDiagnostics`, and multi-rail `IPresentationRouter` implementations.
- **`Surfacekraft.IntelligentUi.Hosting.AgUi`** (ASP.NET Core AG-UI) — `IntelligentUiWidgetAguiAgent`, 4-rail `IntelligentUiAguiAgent`, `IntelligentUiSurfaceEmitter`, `MapIntelligentUiSandboxEndpoints`, `JevPresentationRouterOptionsExtensions.WithA2uiCatalog(...)`, and `IIntelligentUiRunObserver`.

> [!NOTE]
> Looking for a side-by-side comparison of **A2UI**, **Intelligent UI**, and **MCP Apps**? See [Supported Protocols](./supported-protocols.md).

---

## Wire Protocol & Progressive Streaming

`IntelligentUiWidgetAguiAgent` implements CopilotKit's `OpenGenerativeUIMiddleware` wire contract natively in .NET—no Node.js `CopilotRuntime` proxy is required:

1. **Runtime discovery (`GET /info`):** Set `rt.IntelligentUiEnabled = true` in `MapCopilotKitRuntimeEndpoints(...)` (`Surfacekraft.A2ui.Hosting.CopilotKit`) so `<CopilotKit>` v2 frontends advertise `generateSandboxedUi` and inject `designSkill` and `sandboxFunctions` into AG-UI `context`.
2. **Ordered `generateSandboxedUi` parameters:** `initialHeight` → `placeholderMessages` → `css` → `html` → `jsFunctions` → `jsExpressions`.
3. **Incremental AG-UI events (`activityType: "open-generative-ui"`):**
   - `ACTIVITY_SNAPSHOT` (`messageId: "{toolCallId}-activity"`, `{ initialHeight, generating: true }`) emitted lazily on the first parsed parameter so clients never drop early `ACTIVITY_DELTA` patches.
   - `ACTIVITY_DELTA` RFC 6902 patches for `/placeholderMessages/-`, `/css` + `/cssComplete: true`, chunked `/html/-` + `/htmlComplete: true`, `/jsFunctions` + `/jsFunctionsComplete: true`, `/jsExpressions/-` + `/jsExpressionsComplete: true`, and `/generating: false`.
   - When `EmitToolCallEvents = true` (default), `TOOL_CALL_START` and `TOOL_CALL_ARGS` are held until the first `ACTIVITY_SNAPSHOT` is emitted, then flushed in order before `TOOL_CALL_END`—matching `@copilotkit/shared`'s `OpenGenerativeUIMiddleware`.

### Multi-Provider Streaming via `IToolArgsDeltaExtractor` Plugins (Zero Extra Packages)

Standard `Microsoft.Extensions.AI` (`IChatClient.GetStreamingResponseAsync`) adapters buffer tool-call arguments and emit `FunctionCallContent` only after a tool call finishes. Surfacekraft solves this via an AOT-safe, zero-reflection plugin architecture in **`Surfacekraft.Abstractions`** (`IToolArgsDeltaExtractor`, `ToolArgsDeltaExtractorBuilder`, `CompositeToolArgsDeltaExtractor`, `JsonElementToolArgsDeltaExtractor`) without shipping vendor-specific preview NuGet packages:

- **Built-in OpenAI + JSON support:** `OpenAiToolArgsDeltaExtractor` handles OpenAI Chat Completions and Responses API updates out of the box, while `JsonElementToolArgsDeltaExtractor` handles OpenAI, Anthropic, Gemini, and Bedrock raw `JsonElement` shapes automatically.
- **Custom provider SDK adapters in ~15 lines:** Register typed adapters for Anthropic, Google Gemini, or AWS Bedrock SDKs with `AddSurfacekraftToolArgsDeltaExtractor(...)`:

```csharp
using Surfacekraft.Abstractions;

// Example: Anthropic C# SDK streaming adapter (content_block_start / input_json_delta / content_block_stop)
builder.Services.AddSurfacekraftToolArgsDeltaExtractor(
    ToolArgsDeltaExtractorBuilder
        .CreateState<Dictionary<int, (string Id, string Name)>>()
        .On<ContentBlockStartEvent>((state, s) =>
        {
            if (s.ContentBlock is ToolUseBlock tb)
            {
                state[s.Index] = (tb.Id, tb.Name);
                return new ToolArgsDeltaContent(tb.Id, tb.Name, string.Empty);
            }
            return null;
        })
        .On<ContentBlockDeltaEvent>((state, d) =>
            d.Delta is InputJsonDelta json && state.TryGetValue(d.Index, out var call)
                ? new ToolArgsDeltaContent(call.Id, call.Name, json.PartialJson)
                : null)
        .On<ContentBlockStopEvent>((state, stop) =>
            state.TryGetValue(stop.Index, out var call)
                ? new ToolArgsDeltaContent(call.Id, call.Name, string.Empty, isCompleted: true)
                : null)
        .BuildFactory());

// Google Gemini delivers each function call whole in one chunk, so a stateless adapter is enough.
builder.Services.AddSurfacekraftToolArgsDeltaExtractor<GeminiFunctionCallPart>(part =>
    new ToolArgsDeltaContent(part.Id, part.Name, part.ArgsJson, isCompleted: true));

// AWS Bedrock ConverseStream: contentBlockStart / contentBlockDelta / contentBlockStop, keyed by block index.
builder.Services.AddSurfacekraftToolArgsDeltaExtractor(
    ToolArgsDeltaExtractorBuilder
        .CreateState<Dictionary<int, (string Id, string Name)>>()
        .On<ContentBlockStartEvent>((state, s) =>
        {
            if (s.Start?.ToolUse is { } use)
            {
                state[s.ContentBlockIndex] = (use.ToolUseId, use.Name);
                return new ToolArgsDeltaContent(use.ToolUseId, use.Name, string.Empty);
            }
            return null;
        })
        .On<ContentBlockDeltaEvent>((state, d) =>
            d.Delta?.ToolUse is { } delta && state.TryGetValue(d.ContentBlockIndex, out var call)
                ? new ToolArgsDeltaContent(call.Id, call.Name, delta.Input)
                : null)
        .On<ContentBlockStopEvent>((state, stop) =>
            state.TryGetValue(stop.ContentBlockIndex, out var call)
                ? new ToolArgsDeltaContent(call.Id, call.Name, string.Empty, isCompleted: true)
                : null)
        .BuildFactory());
```

The vendor type names (`ContentBlockStartEvent`, `GeminiFunctionCallPart`, …) are placeholders for the types your SDK exposes in `ChatResponseUpdate.RawRepresentation`; the adapter only needs a type test and the call id, tool name, and JSON fragment. The tested shape of each recipe is in `MultiProviderDeltaExtractorTests`. The same registrations feed `.UseMcpApps()`.

- **Automatic buffered fallback:** If no streaming extractor matches a provider's raw update type, `IntelligentUiChatClient` automatically falls back to materialized `FunctionCallContent` with full validation and retries.

---

## Pure `Microsoft.Extensions.AI` Usage (No ASP.NET Core)

```csharp
using Microsoft.Extensions.AI;
using Surfacekraft.IntelligentUi;

IChatClient client = innerClient
    .AsBuilder()
    .UseIntelligentUi(options =>
    {
        options.ValidateOutput = true;
        options.MaxValidationRetries = 1;
        options.RetryOnStreamedValidationError = true;
        options.CspOptions = new IntelligentUiCspOptions();
    })
    .Build();

await foreach (var update in client.GetStreamingResponseAsync(messages))
{
    foreach (var item in update.Contents)
    {
        if (item is IntelligentUiDeltaContent delta) { /* stream to UI */ }
        if (item is IntelligentUiPayloadContent final) { /* completed payload */ }
        if (item is IntelligentUiValidationContent val) { /* guardrail findings */ }
    }
}
```

---

## Standalone Intelligent UI Host

```csharp
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Hosting.CopilotKit;
using Surfacekraft.IntelligentUi;
using Surfacekraft.IntelligentUi.Hosting.AgUi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddIntelligentUiHostFunctions(registry =>
{
    registry.Register(new IntelligentUiHostFunction(
        name: "getServerTime",
        description: "Returns the current UTC timestamp.",
        handler: (_, _) => Task.FromResult<System.Text.Json.Nodes.JsonNode?>(
            new System.Text.Json.Nodes.JsonObject { ["utcNow"] = DateTimeOffset.UtcNow.ToString("O") }),
        readOnlyHint: true));
});

builder.Services.AddSingleton(sp => new IntelligentUiWidgetAguiAgent(
    sp.GetRequiredService<IChatClient>(),
    new IntelligentUiWidgetAguiAgentOptions
    {
        Name = "default",
        MaxValidationRetries = 1,
        RetryOnStreamedValidationError = true,
        CspOptions = new IntelligentUiCspOptions(),
        HostFunctions = sp.GetRequiredService<IntelligentUiHostFunctionRegistry>(),
        RecallPriorWidgetSourceOnEdit = true,
    },
    sp.GetRequiredService<ActiveRunRegistry>(),
    sp.GetService<ILoggerFactory>()));

var app = builder.Build();

app.UseAguiActivityMessageCompatibility("/api/copilotkit/agent/default/run");

app.MapAGUIServer(
    "/api/copilotkit/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<IntelligentUiWidgetAguiAgent>());

app.MapIntelligentUiSandboxEndpoints("/api/intelligent-ui");

app.MapCopilotKitRuntimeEndpoints(rt =>
{
    rt.RoutePrefix = "/api/copilotkit";
    rt.A2uiEnabled = false;
    rt.IntelligentUiEnabled = true;
});

app.Run();
```

---

## Hybrid Intelligent UI Routing (`IntelligentUiAguiAgent`)

Compose plain text, `A2uiAguiAgent`, and `IntelligentUiWidgetAguiAgent` behind a single AG-UI endpoint with an `IPresentationRouter`:

| Router | Purpose |
| --- | --- |
| `ChatClientPresentationRouter` | Provider-agnostic structured JSON classifier backed by any `IChatClient`, aware of the active A2UI catalog summary, with safe fallback |
| `JevPresentationRouter` | Adapter for TypeSafe's System One (Jev) API (`TYPESAFE_API_KEY`), matching `CopilotKit/OpenIntelligentUI`'s visualization taxonomy |
| `FixedPresentationRouter` | Deterministic rail override for single-rail deployments or testing |

```csharp
IPresentationRouter router = new ChatClientPresentationRouter(
    chatClient,
    fallbackMode: PresentationMode.A2ui,
    loggerFactory: loggerFactory);

var hybridAgent = new IntelligentUiAguiAgent(
    a2uiAgent,
    widgetAgent,
    chatClient,
    router,
    new IntelligentUiAguiAgentOptions
    {
        EmitRoutingEvent = true,          // emits CUSTOM "surfacekraft.routing"
        StickyA2uiSurfaceUpdates = true,  // keeps in-place A2UI edits on A2UI
    },
    runRegistry,
    loggerFactory);
```

Clients can override routing per turn via `forwardedProps.rail`: `"a2ui"`, `"intelligent-ui"`, `"text"`, or `"auto"` (legacy wire alias `"open-gen-ui"` is also accepted). See [`samples/getting-started/07-IntelligentUiServer`](../samples/getting-started/07-IntelligentUiServer) for a complete runnable host.

---

## Static Sandbox Guardrails & Client Security Model

`IntelligentUiValidator` checks generated payloads server-side before buffered emission (and logs diagnostics on streamed calls):

| Code | Severity | Check |
| --- | --- | --- |
| `IUI001` | Error | Missing or empty `html` |
| `IUI002` | Error | Forbidden same-origin storage/cookies (`localStorage`, `sessionStorage`, `document.cookie`, `indexedDB`) |
| `IUI003` | Error | Relative same-origin `fetch("/...")` |
| `IUI004` | Error | Top-level `await` in classic-script `jsFunctions` / `jsExpressions` |
| `IUI005` | Warning | `initialHeight` outside `[50, 4000]` px |
| `IUI006` | Warning | `DOMContentLoaded` / `window.onload` listener inside `jsFunctions` / `jsExpressions` |
| `IUI007` | Warning *(or Error via `CspOptions.TreatUnapprovedOriginsAsError`)* | External `<script src>`, `<link href>`, `import(...)`, or `fetch("https://...")` targeting an origin outside `IntelligentUiCspOptions` |

### Self-Healing, Multi-Turn Continuity & Typed Host Functions

- **Streaming-safe retries:** Set `RetryOnStreamedValidationError = true` (with `MaxValidationRetries > 0`) so critical `IUI001`–`IUI004`/`IUI007` violations automatically re-prompt and emit a replacement `ACTIVITY_SNAPSHOT` (`Replace = true`) on the same activity message ID.
- **Structured runtime error repair:** Frontends can send `forwardedProps.intelligentUi.runtimeError` (`{ widgetMessageId, errorMessage, sourceSnippet }`) so `IntelligentUiWidgetAguiAgent` crafts a targeted repair prompt.
- **Widget continuity:** Optional `title`, `summary`, and `libraries` fields enrich `AguiConversationInspector` history (`[Rendered interactive widget: "Title" — Summary]`), and opt-in `RecallPriorWidgetSourceOnEdit = true` supplies bounded prior HTML/CSS/JS on explicit edit turns.
- **Mediated host functions:** Register typed `IntelligentUiHostFunction` handlers with `AddIntelligentUiHostFunctions(...)` and `MapIntelligentUiSandboxEndpoints("/api/intelligent-ui")`. Functions are automatically advertised to the LLM and protected by deny-by-default `IntelligentUiHostFunctionPolicy` with single-use confirmation challenge tokens for non-read-only or destructive calls. Set `RequireSession = true` to reject calls without a session binding, and `MaxPendingChallenges` (default 512) bounds the outstanding challenges.

> [!WARNING]
> Because Intelligent UI widgets execute model-authored JavaScript in the browser, clients must always render widgets inside an isolated `<iframe sandbox="allow-scripts">` (never `allow-same-origin`), enforce a strict Content-Security-Policy CDN allowlist, clamp reported resize heights, and validate all `Websandbox.connection.remote.*` host callbacks (`sendPrompt`, HTTPS-only `openLink`).

The Surfacekraft Playground (`samples/Surfacekraft.A2ui.Playground/ClientApp/src/components/intelligent-ui/`) implements this full sandbox boundary with a nonce-authenticated `postMessage` bridge and live CSS token synchronization across all four Playground design systems (`surfacekraft`, `shadcn`, `material`, `byoc`) and light/dark themes.
