using System.ClientModel;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using OpenAI;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;

var builder = WebApplication.CreateBuilder(args);

var endpoint = Environment.GetEnvironmentVariable("OPENAI_ENDPOINT");
var model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-6-luna";
var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
var hasLlmConfig = !string.IsNullOrWhiteSpace(apiKey) || !string.IsNullOrWhiteSpace(endpoint);

// 1. Register AG-UI server hosting and per-thread cancellation registry.
builder.Services.AddA2uiAguiHosting();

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

// 3. Register A2uiAguiAgent with the v1.0 Basic Catalog.
builder.Services.AddSingleton(sp =>
{
    var catalogConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
    var generator = new A2uiGenerator([catalogConfig]);
    var options = new A2uiAguiAgentOptions
    {
        Name = "default",
        Description = "Minimal A2UI v1.0 AG-UI Assistant",
        Catalog = catalogConfig.Catalog,
        ChatClientOptions = new A2uiChatClientOptions
        {
            Generator = generator,
            DefaultFormat = A2uiInferenceFormat.Express,
            MaxCompileRetries = 1,
            EnableExpressToDirectJsonFallback = true,
        },
        Envelope = new A2uiSurfaceEnvelopeOptions
        {
            OperationsPropertyName = "operations",
        },
    };

    return new A2uiAguiAgent(
        sp.GetRequiredService<IChatClient>(),
        options,
        sp.GetRequiredService<ActiveRunRegistry>(),
        sp.GetService<ILoggerFactory>());
});

// 4. Register the Express decompiler used by POST /api/express.
builder.Services.AddSingleton(_ =>
    new A2uiExpressDecompilerService(BasicCatalog.GetCatalog(A2uiVersion.V10)));

var app = builder.Build();

if (!hasLlmConfig)
{
    app.Logger.LogWarning(
        "OPENAI_API_KEY and OPENAI_ENDPOINT are unset. Static UI and /api/express work immediately; set credentials to call /api/agui/agent/default/run.");
}

app.UseDefaultFiles();
app.UseStaticFiles();

// Preserve incoming "role": "activity" surface snapshots across multi-turn AG-UI requests.
app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");

app.MapAGUIServer(
    "/api/agui/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());

app.MapA2uiExpressEndpoint("/api/express");

app.Run();
