using System.ClientModel;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using OpenAI;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Hosting.CopilotKit;
using Surfacekraft.IntelligentUi;
using Surfacekraft.IntelligentUi.Hosting.AgUi;

var builder = WebApplication.CreateBuilder(args);

var endpoint = Environment.GetEnvironmentVariable("OPENAI_ENDPOINT");
var model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-6-luna";
var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
var hasLlmConfig = !string.IsNullOrWhiteSpace(apiKey) || !string.IsNullOrWhiteSpace(endpoint);

// 1. Register AG-UI + Open Intelligent UI hosting with typed server host functions.
builder.Services.AddIntelligentUiHostFunctions(registry =>
{
    registry.Register(new IntelligentUiHostFunction(
        name: "getServerTime",
        description: "Returns the current UTC timestamp from the .NET server.",
        handler: (_, _) => Task.FromResult<System.Text.Json.Nodes.JsonNode?>(
            new System.Text.Json.Nodes.JsonObject { ["utcNow"] = DateTimeOffset.UtcNow.ToString("O") }),
        readOnlyHint: true));
});

// 2. Register the underlying OpenAI-compatible IChatClient.
builder.Services.AddSingleton<IChatClient>(_ =>
{
    if (!hasLlmConfig)
    {
        throw new InvalidOperationException(
            "No LLM credentials configured. Set OPENAI_API_KEY or OPENAI_ENDPOINT (e.g. http://localhost:11434/v1 for Ollama).");
    }

    return string.IsNullOrWhiteSpace(endpoint)
        ? new OpenAIClient(apiKey!).GetChatClient(model).AsIChatClient()
        : new OpenAIClient(
                new ApiKeyCredential(apiKey ?? "ollama"),
                new OpenAIClientOptions { Endpoint = new Uri(endpoint) })
            .GetChatClient(model).AsIChatClient();
});

// 3. Register the hybrid IntelligentUiAguiAgent (Text + A2UI + Intelligent UI Widgets).
builder.Services.AddSingleton(sp =>
{
    var chatClient = sp.GetRequiredService<IChatClient>();
    var registry = sp.GetRequiredService<ActiveRunRegistry>();
    var loggerFactory = sp.GetService<ILoggerFactory>();

    var catalogConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
    var generator = new A2uiGenerator([catalogConfig]);

    var a2uiAgent = new A2uiAguiAgent(
        chatClient,
        new A2uiAguiAgentOptions
        {
            Name = "default",
            Catalog = catalogConfig.Catalog,
            ChatClientOptions = new A2uiChatClientOptions
            {
                Generator = generator,
                DefaultFormat = A2uiInferenceFormat.Express,
                MaxCompileRetries = 1,
                EnableExpressToDirectJsonFallback = true,
            },
        }.UseCopilotKit(),
        registry,
        loggerFactory);

    var hostFunctions = sp.GetRequiredService<IntelligentUiHostFunctionRegistry>();

    var widgetAgent = new IntelligentUiWidgetAguiAgent(
        chatClient,
        new IntelligentUiWidgetAguiAgentOptions
        {
            Name = "default",
            MaxValidationRetries = 1,
            RetryOnStreamedValidationError = true,
            CspOptions = new IntelligentUiCspOptions(),
            HostFunctions = hostFunctions,
            RecallPriorWidgetSourceOnEdit = true,
        },
        registry,
        loggerFactory);

    IPresentationRouter router = new ChatClientPresentationRouter(
        chatClient,
        fallbackMode: PresentationMode.IntelligentUi,
        loggerFactory: loggerFactory);

    return new IntelligentUiAguiAgent(
        a2uiAgent,
        widgetAgent,
        chatClient,
        router,
        new IntelligentUiAguiAgentOptions
        {
            Name = "default",
            Description = "Hybrid Intelligent UI .NET Agent (Text + A2UI + Intelligent UI Widgets)",
            CatalogSummaryResolver = _ => A2uiCatalogSummaryBuilder.Build(catalogConfig.Catalog),
        },
        registry,
        loggerFactory);
});

var app = builder.Build();

if (!hasLlmConfig)
{
    app.Logger.LogWarning(
        "OPENAI_API_KEY and OPENAI_ENDPOINT are unset. /api/copilotkit/info works immediately; set credentials to call /api/copilotkit/agent/default/run.");
}

// Preserve incoming "role": "activity" messages across multi-turn AG-UI requests.
app.UseAguiActivityMessageCompatibility("/api/copilotkit/agent/default/run");

app.MapAGUIServer(
    "/api/copilotkit/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<IntelligentUiAguiAgent>());

app.MapIntelligentUiSandboxEndpoints();

// Advertise both A2UI and Intelligent UI (wire flag openGenerativeUIEnabled) so CopilotKit v2 frontends connect directly with zero Node proxy.
app.MapCopilotKitRuntimeEndpoints(rt =>
{
    rt.RoutePrefix = "/api/copilotkit";
    rt.AgentId = "default";
    rt.AgentDescription = "Hybrid Intelligent UI .NET Agent (Text + A2UI + Intelligent UI Widgets)";
    rt.A2uiEnabled = true;
    rt.IntelligentUiEnabled = true;
});

app.MapGet("/", () => Results.Json(new
{
    service = "Surfacekraft 07-IntelligentUiServer",
    info = "/api/copilotkit/info",
    run = "/api/copilotkit/agent/default/run",
    rails = new[] { "auto", "a2ui", "intelligent-ui", "text" },
}));

app.Run();
