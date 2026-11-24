using System.ClientModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using A2UI.Hosting.AGUI;
using A2UI.Hosting.CopilotKit;
using A2uiPlayground.Sample;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using OpenAI;
using Yarp.ReverseProxy.Configuration;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var playgroundOptions = PlaygroundOptions.FromConfiguration(builder.Configuration);
builder.Services.AddSingleton(playgroundOptions);
builder.Services.AddSingleton<CatalogService>();
builder.Services.AddA2uiCopilotKitHosting();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.Services.AddSingleton<IChatClient>(sp =>
{
    var opts = sp.GetRequiredService<PlaygroundOptions>();
    if (!opts.IsModelConfigured)
    {
        return new UnconfiguredChatClient();
    }

    var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(opts.OpenAiEndpoint!) };
    var openAiClient = new OpenAIClient(new ApiKeyCredential(opts.OpenAiApiKey!), clientOptions);
    var loggerFactory = sp.GetService<ILoggerFactory>();
    return openAiClient
        .GetChatClient(opts.OpenAiModel!)
        .AsIChatClient()
        .AsBuilder()
        .UseOpenTelemetry(loggerFactory: loggerFactory)
        .Build(sp);
});

builder.Services.AddSingleton<A2uiPlaygroundAgent>();

builder.Services
    .AddReverseProxy()
    .LoadFromMemory(
        routes:
        [
            new RouteConfig
            {
                RouteId = "playground-frontend",
                ClusterId = "playground-nextjs",
                Match = new RouteMatch { Path = "/{**catch-all}" },
            },
        ],
        clusters:
        [
            new ClusterConfig
            {
                ClusterId = "playground-nextjs",
                Destinations = new Dictionary<string, DestinationConfig>(StringComparer.OrdinalIgnoreCase)
                {
                    ["nextjs"] = new() { Address = playgroundOptions.FrontendUrl },
                },
            },
        ]);

var app = builder.Build();

// Preserve incoming "role": "activity" surface snapshots before MapAGUIServer runs
// (AGUI.Abstractions 1.0.0 throws on role "activity" in MapChatRole).
app.UseAguiActivityMessageCompatibility("/api/copilotkit/agent/default/run");

// Standard Microsoft Agent Framework AG-UI endpoint powering the unmodified Playground frontend.
app.MapAGUIServer(
    "/api/copilotkit/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiPlaygroundAgent>());

// CopilotKit Runtime v2 companion endpoints (/info, /agent/{id}/connect, /agent/{id}/stop/{threadId})
app.MapCopilotKitRuntimeEndpoints(opts =>
{
    opts.AgentId = "default";
    opts.AgentDescription = "A2UI Playground .NET Agent (Microsoft Agent Framework + A2UI.AgentSdk)";
    opts.AgentClassName = nameof(A2uiPlaygroundAgent);
});

// Model availability picker: maps the configured OpenAI-compatible model to the Playground's `gpt` slot.
app.MapGet("/api/models", (PlaygroundOptions opts, HttpResponse response) =>
{
    response.Headers.CacheControl = "no-store";
    var configured = opts.IsModelConfigured;
    var models = new object[]
    {
        new
        {
            id = "gemini",
            available = false,
            note = "Not configured on .NET host",
            reason = "Configured via OPENAI_ENDPOINT / OPENAI_MODEL / OPENAI_API_KEY (select GPT).",
        },
        new
        {
            id = "gemma",
            available = false,
            note = "Not configured on .NET host",
            reason = "Configured via OPENAI_ENDPOINT / OPENAI_MODEL / OPENAI_API_KEY (select GPT).",
        },
        new
        {
            id = "gpt",
            available = configured,
            note = configured ? opts.EffectiveModelName : "OpenAI-compatible (.NET)",
            reason = configured
                ? (string?)null
                : "Set OPENAI_ENDPOINT, OPENAI_MODEL, and OPENAI_API_KEY.",
        },
    };

    return Results.Json(new { models });
});

// A2UI 1.0 JSON -> Express decompiler endpoint powering the Playground's JSON/Express inspector tab.
app.MapA2uiExpressEndpoint(sp => sp.GetRequiredService<CatalogService>().DecompilerService);

// Aspire ServiceDefaults health endpoints (/health, /alive in Development) before YARP catch-all.
app.MapDefaultEndpoints();

// Forward everything else (Playground UI, /components, /watch, /_next/**, HMR WebSockets) to Next.js.
app.MapReverseProxy();

// Initialize CatalogService eagerly once the host has started (so OpenTelemetry listeners
// registered by AddServiceDefaults are already active) so catalog load diagnostics are captured.
app.Lifetime.ApplicationStarted.Register(() =>
{
    var startupCatalog = app.Services.GetRequiredService<CatalogService>();
    app.Logger.LogInformation(
        "A2UI Playground .NET host ready: catalog={CatalogId} ({ComponentCount} components), model={Model}, frontendProxy={FrontendUrl}",
        startupCatalog.CatalogId,
        startupCatalog.Catalog.Components.Count,
        playgroundOptions.EffectiveModelName,
        playgroundOptions.FrontendUrl);
});

app.Run();

public partial class Program;

internal sealed class UnconfiguredChatClient : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(
            "OpenAI endpoint is not configured. Set OPENAI_ENDPOINT, OPENAI_MODEL, and OPENAI_API_KEY.");

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        throw new InvalidOperationException(
            "OpenAI endpoint is not configured. Set OPENAI_ENDPOINT, OPENAI_MODEL, and OPENAI_API_KEY.");
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
