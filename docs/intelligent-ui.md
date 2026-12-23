# Open Intelligent UI (`Surfacekraft.IntelligentUi`)

**`Surfacekraft.IntelligentUi`** extends Surfacekraft with native .NET 10 support for **Open Intelligent UI** (wire-compatible with CopilotKit v2's `open-generative-ui` / `generateSandboxedUi` protocol) alongside Surfacekraft's A2UI v1.0 rail.

- **Use A2UI (`Surfacekraft.A2ui.*`)** when you want schema-validated, design-system-independent application UIs (dashboards, tables, forms, KPI cards) that update in place across turns.
- **Use Intelligent UI Widgets (`Surfacekraft.IntelligentUi`)** as a companion rail when an answer benefits from bespoke interactive visuals outside a fixed component catalog—such as 3D models (`three`), custom physics/algorithm diagrams, calculators, D3/Chart.js visualizations, or interactive maps—rendered inside an isolated iframe sandbox.
- **Use `IntelligentUiAguiAgent`** to combine direct text, A2UI, and Intelligent UI widgets behind a single AG-UI endpoint with per-turn presentation routing.

---

## Wire Protocol & Progressive Streaming

`IntelligentUiWidgetAguiAgent` implements CopilotKit's `OpenGenerativeUIMiddleware` wire contract natively in .NET—no Node.js `CopilotRuntime` proxy is required:

1. **Runtime discovery (`GET /info`):** Set `rt.IntelligentUiEnabled = true` in `MapCopilotKitRuntimeEndpoints(...)` (`Surfacekraft.A2ui.Hosting.CopilotKit`) so `<CopilotKit>` v2 frontends advertise `generateSandboxedUi` and inject `designSkill` and `sandboxFunctions` into AG-UI `context`.
2. **Ordered `generateSandboxedUi` parameters:** `initialHeight` → `placeholderMessages` → `css` → `html` → `jsFunctions` → `jsExpressions`.
3. **Incremental AG-UI events (`activityType: "open-generative-ui"`):**
   - `ACTIVITY_SNAPSHOT` (`messageId: "{toolCallId}-activity"`, `{ initialHeight, generating: true }`) emitted lazily on the first parsed parameter so clients never drop early `ACTIVITY_DELTA` patches.
   - `ACTIVITY_DELTA` RFC 6902 patches for `/placeholderMessages/-`, `/css` + `/cssComplete: true`, chunked `/html/-` + `/htmlComplete: true`, `/jsFunctions` + `/jsFunctionsComplete: true`, `/jsExpressions/-` + `/jsExpressionsComplete: true`, and `/generating: false`.
   - When `EmitToolCallEvents = true` (default), `TOOL_CALL_START` and `TOOL_CALL_ARGS` are held until the first `ACTIVITY_SNAPSHOT` is emitted, then flushed in order before `TOOL_CALL_END`—matching `@copilotkit/shared`'s `OpenGenerativeUIMiddleware`.

### How Native .NET Progressive Streaming Works

Standard `Microsoft.Extensions.AI` (`IChatClient.GetStreamingResponseAsync`) adapters buffer tool-call arguments and emit `FunctionCallContent` only after a tool call finishes. `Surfacekraft.IntelligentUi` solves this without bypassing `IChatClient`:

- **`OpenAiToolArgsDeltaExtractor`** inspects `ChatResponseUpdate.RawRepresentation` in real time for both **OpenAI Chat Completions** (`StreamingChatCompletionUpdate.ToolCallUpdates`, covering OpenAI, Azure OpenAI, OpenRouter, Ollama, LM Studio, and vLLM) and the **OpenAI Responses API** (`StreamingResponseOutputItemAddedUpdate` / `StreamingResponseFunctionCallArgumentsDeltaUpdate`).
- **`IntelligentUiArgsParser`** is an AOT-safe, character-level streaming JSON parser that decodes RFC 8259 escapes, never splits UTF-16 surrogate pairs across chunks, and flushes `/html/-` deltas as tokens arrive.
- **Automatic buffered fallback:** For providers that only yield materialized `FunctionCallContent`, `IntelligentUiWidgetAguiAgent` validates the payload via `IntelligentUiValidator`, optionally retries (`MaxValidationRetries`), and emits the ordered `open-generative-ui` event sequence via `IntelligentUiSurfaceEmitter.EmitPayload(...)`.
- **Declaration-only tool injection:** `IntelligentUiToolDeclaration` inherits from `AIFunctionDeclaration` (not `AIFunction`), so `UseFunctionInvocation()` continues executing backend/MCP tools in the same pipeline without intercepting `generateSandboxedUi`.

---

## Standalone Intelligent UI Host

```csharp
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Hosting.CopilotKit;
using Surfacekraft.IntelligentUi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddIntelligentUiHosting();

builder.Services.AddSingleton(sp => new IntelligentUiWidgetAguiAgent(
    sp.GetRequiredService<IChatClient>(),
    new IntelligentUiWidgetAguiAgentOptions
    {
        Name = "default",
        MaxValidationRetries = 1,
    },
    sp.GetRequiredService<ActiveRunRegistry>(),
    sp.GetService<ILoggerFactory>()));

var app = builder.Build();

app.UseAguiActivityMessageCompatibility("/api/copilotkit/agent/default/run");

app.MapAGUIServer(
    "/api/copilotkit/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<IntelligentUiWidgetAguiAgent>());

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

> [!WARNING]
> Because Intelligent UI widgets execute model-authored JavaScript in the browser, clients must always render widgets inside an isolated `<iframe sandbox="allow-scripts">` (never `allow-same-origin`), enforce a strict Content-Security-Policy CDN allowlist, clamp reported resize heights, and validate all `Websandbox.connection.remote.*` host callbacks (`sendPrompt`, HTTPS-only `openLink`).

The Surfacekraft Playground (`samples/Surfacekraft.A2ui.Playground/ClientApp/src/components/intelligent-ui/`) implements this full sandbox boundary with a nonce-authenticated `postMessage` bridge and live CSS token synchronization across all four Playground design systems (`surfacekraft`, `shadcn`, `material`, `byoc`) and light/dark themes.
