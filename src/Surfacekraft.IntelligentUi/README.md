# Surfacekraft.IntelligentUi

**Open Intelligent UI** support for .NET 10, `Microsoft.Extensions.AI`, and ASP.NET Core AG-UI hosts (wire-compatible with CopilotKit v2's `open-generative-ui` / `generateSandboxedUi` protocol).

## What's Included

- **AG-UI activity emitter (`IntelligentUiSurfaceEmitter`):** Emits CopilotKit-compatible `ACTIVITY_SNAPSHOT` and RFC 6902 `ACTIVITY_DELTA` events (`initialHeight`, `placeholderMessages`, `css`/`cssComplete`, chunked `html`/`htmlComplete`, `jsFunctions`/`jsFunctionsComplete`, `jsExpressions`/`jsExpressionsComplete`, and `generating: false`).
- **Native .NET progressive streaming (`IntelligentUiArgsParser` + `OpenAiToolArgsDeltaExtractor`):** AOT-safe character-level incremental JSON parser that streams `html` chunks live from OpenAI Chat Completions (`StreamingChatCompletionUpdate.ToolCallUpdates`) and Responses API (`StreamingResponseFunctionCallArgumentsDeltaUpdate`) without a Node.js proxy, falling back automatically to buffered `FunctionCallContent` on providers that do not expose raw deltas.
- **Open Intelligent UI agent (`IntelligentUiWidgetAguiAgent`):** Reusable `AIAgent` for `MapAGUIServer` with `generateSandboxedUi` declaration-only tool injection, AG-UI `context` (`designSkill` / `sandboxFunctions`) forwarding, static sandbox validation (`IntelligentUiValidator`), and `ActiveRunRegistry` cancellation.

## Quick Start

```csharp
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Hosting.CopilotKit;
using Surfacekraft.IntelligentUi;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddIntelligentUiHosting();
builder.Services.AddSingleton(sp => new IntelligentUiWidgetAguiAgent(
    sp.GetRequiredService<IChatClient>(),
    new IntelligentUiWidgetAguiAgentOptions(),
    sp.GetRequiredService<ActiveRunRegistry>(),
    sp.GetService<ILoggerFactory>()));

var app = builder.Build();
app.UseAguiActivityMessageCompatibility("/api/copilotkit/agent/default/run");
app.MapAGUIServer(
    "/api/copilotkit/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<IntelligentUiWidgetAguiAgent>());
app.MapCopilotKitRuntimeEndpoints(rt =>
{
    rt.IntelligentUiEnabled = true;
});
app.Run();
```
