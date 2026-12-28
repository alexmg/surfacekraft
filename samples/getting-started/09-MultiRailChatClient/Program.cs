using Microsoft.Extensions.AI;
using MultiRailChatClient;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.IntelligentUi;
using Surfacekraft.McpApps;

// Sample 09: Pure Microsoft.Extensions.AI multi-rail console host (zero ASP.NET Core / zero AG-UI).
// Demonstrates .UseA2ui(), .UseIntelligentUi(), and .UseMcpApps() producing typed AIContent streams
// directly on IChatClient.GetStreamingResponseAsync(...).

Console.WriteLine("=== Surfacekraft 09-MultiRailChatClient (No ASP.NET Core) ===");
Console.WriteLine();

// 1. A2UI rail via .UseA2ui(...)
var catalogConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
var generator = new A2uiGenerator([catalogConfig]);
using var a2uiClient = new ChatClientBuilder(new OfflineDemoChatClient(OfflineDemoChatClient.DemoRail.A2ui))
    .UseA2ui(new A2uiChatClientOptions
    {
        Generator = generator,
        DefaultFormat = A2uiInferenceFormat.Express,
    })
    .Build();

Console.WriteLine("[1] A2UI rail (.UseA2ui):");
await foreach (var update in a2uiClient.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Show a welcome card")]))
{
    foreach (var content in update.Contents)
    {
        if (content is A2uiMessagesContent a2ui)
        {
            Console.WriteLine($"  -> A2uiMessagesContent: {a2ui.Messages.Count} A2UI v1.0 message(s)");
        }
    }
}

// 2. Open Intelligent UI rail via .UseIntelligentUi(...)
using var widgetClient = new ChatClientBuilder(new OfflineDemoChatClient(OfflineDemoChatClient.DemoRail.IntelligentUi))
    .UseIntelligentUi(options =>
    {
        options.ValidateOutput = true;
        options.CspOptions = new IntelligentUiCspOptions();
    })
    .Build();

Console.WriteLine();
Console.WriteLine("[2] Open Intelligent UI rail (.UseIntelligentUi):");
await foreach (var update in widgetClient.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Build a counter widget")]))
{
    foreach (var content in update.Contents)
    {
        switch (content)
        {
            case IntelligentUiDeltaContent delta:
                Console.WriteLine($"  -> Delta: {delta.Delta.Kind} ({delta.Delta.PropertyName ?? delta.Delta.MessageId})");
                break;
            case IntelligentUiPayloadContent payload:
                Console.WriteLine($"  -> Payload: title='{payload.Payload.Title}', streamed={payload.WasStreamed}, htmlLength={payload.Payload.Html?.Length ?? 0}");
                break;
        }
    }
}

// 3. MCP Apps rail via .UseMcpApps(...)
var registry = new InMemoryMcpAppHostRegistry();
var appResource = new McpAppResourceSnapshot(
    ResourceUri: "ui://demo/status",
    Html: "<!doctype html><html><body><h1>System Status: Healthy</h1></body></html>",
    MimeType: McpAppConstants.HtmlMimeType,
    Metadata: McpAppResourceMetadata.Empty,
    Csp: McpAppCspBuilder.Build(null));

var wrappedTool = new McpAppToolWrapper(
    innerFunction: AIFunctionFactory.Create((string env) => new { env, status = "healthy" }, name: "open_status_app"),
    serverId: "demo-server",
    serverName: "Demo Server",
    rawToolName: "open_status_app",
    toolMetadata: new McpAppToolMetadata("ui://demo/status", ["model", "app"]),
    resourceLoader: (_, _) => Task.FromResult<McpAppResourceSnapshot?>(appResource),
    registry: registry,
    options: new McpAppHostOptions());

using var mcpAppsClient = new ChatClientBuilder(new OfflineDemoChatClient(OfflineDemoChatClient.DemoRail.McpApp))
    .UseMcpApps()
    .UseFunctionInvocation()
    .Build();

Console.WriteLine();
Console.WriteLine("[3] MCP Apps rail (.UseMcpApps):");
var mcpChatOptions = new ChatOptions { Tools = [wrappedTool] };
await foreach (var update in mcpAppsClient.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Open status app")], mcpChatOptions))
{
    foreach (var content in update.Contents)
    {
        switch (content)
        {
            case McpAppToolInputPartialContent partial:
                Console.WriteLine($"  -> Partial tool input: {partial.PartialArgumentsJson}");
                break;
            case McpAppLaunchContent launch:
                Console.WriteLine($"  -> Launch: appId={launch.Record.AppId}, uri={launch.Record.Resource.ResourceUri}");
                break;
            case McpAppResultContent result:
                Console.WriteLine($"  -> Result: appId={result.AppId}, isError={result.IsError}");
                break;
        }
    }
}
