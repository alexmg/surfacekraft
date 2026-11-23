using System.ClientModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using A2uiPlayground.Sample;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using OpenAI;
using Yarp.ReverseProxy.Configuration;

const int MaxExpressBodyBytes = 512 * 1024;
const int MaxExpressComponents = 200;

var builder = WebApplication.CreateBuilder(args);

var playgroundOptions = PlaygroundOptions.FromConfiguration(builder.Configuration);
builder.Services.AddSingleton(playgroundOptions);
builder.Services.AddSingleton<CatalogService>();
builder.Services.AddSingleton<ActiveRunRegistry>();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.Services.AddAGUIServer();

builder.Services.AddSingleton<IChatClient>(sp =>
{
    var opts = sp.GetRequiredService<PlaygroundOptions>();
    if (!opts.IsModelConfigured)
    {
        return new UnconfiguredChatClient();
    }

    var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(opts.OpenAiEndpoint!) };
    var openAiClient = new OpenAIClient(new ApiKeyCredential(opts.OpenAiApiKey!), clientOptions);
    return openAiClient.GetChatClient(opts.OpenAiModel!).AsIChatClient();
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

// Thin CopilotKit Runtime v2 companion endpoints
app.MapGet("/api/copilotkit/info", () => Results.Json(new
{
    version = "1.85.0-dotnet",
    agents = new Dictionary<string, object>
    {
        ["default"] = new
        {
            name = "default",
            description = "A2UI Playground .NET Agent (Microsoft Agent Framework + A2UI.AgentSdk)",
            className = nameof(A2uiPlaygroundAgent),
        },
    },
    audioFileTranscriptionEnabled = false,
}));

app.MapPost("/api/copilotkit/agent/{agentId}/connect", async (string agentId, HttpContext ctx) =>
{
    if (!string.Equals(agentId, "default", StringComparison.Ordinal))
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        await ctx.Response.WriteAsJsonAsync(new { error = $"Agent '{agentId}' not found." }, ctx.RequestAborted);
        return;
    }

    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";
    await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
});

app.MapPost("/api/copilotkit/agent/{agentId}/stop/{threadId}", async (
    string agentId,
    string threadId,
    HttpRequest request,
    ActiveRunRegistry registry) =>
{
    if (!string.Equals(agentId, "default", StringComparison.Ordinal))
    {
        return Results.NotFound(new { error = $"Agent '{agentId}' not found." });
    }

    string? runId = null;
    using (var reader = new StreamReader(request.Body))
    {
        var raw = (await reader.ReadToEndAsync(request.HttpContext.RequestAborted)).Trim();
        if (raw.Length > 0)
        {
            try
            {
                using var doc = JsonDocument.Parse(raw);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return Results.BadRequest(new { error = "Invalid stop request" });
                }

                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (!string.Equals(prop.Name, "runId", StringComparison.Ordinal))
                    {
                        return Results.BadRequest(new { error = "Invalid stop request" });
                    }

                    if (prop.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(prop.Value.GetString()))
                    {
                        return Results.BadRequest(new { error = "Invalid runId" });
                    }

                    runId = prop.Value.GetString();
                }
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid stop request" });
            }
        }
    }

    var stopped = registry.TryStop(threadId, runId);
    if (!stopped)
    {
        return Results.Json(new { stopped = false });
    }

    return Results.Json(new
    {
        stopped = true,
        interrupt = new
        {
            type = "RUN_ERROR",
            message = "Run stopped by user",
            code = "STOPPED",
        },
    });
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
app.MapPost("/api/express", async (HttpRequest request, CatalogService catalogService, ILogger<Program> logger) =>
{
    if (request.ContentLength > MaxExpressBodyBytes)
    {
        return Results.Json(
            new { error = "The surface is too large to decompile here." },
            statusCode: StatusCodes.Status413PayloadTooLarge);
    }

    using var ms = new MemoryStream();
    var buffer = new byte[8192];
    int totalRead = 0;
    int read;
    while ((read = await request.Body.ReadAsync(buffer, request.HttpContext.RequestAborted)) > 0)
    {
        totalRead += read;
        if (totalRead > MaxExpressBodyBytes)
        {
            return Results.Json(
                new { error = "The surface is too large to decompile here." },
                statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        ms.Write(buffer, 0, read);
    }

    JsonNode? parsed;
    try
    {
        parsed = JsonNode.Parse(ms.ToArray());
    }
    catch (JsonException)
    {
        return Results.BadRequest(new { error = "Expected JSON: { ops: [...] }" });
    }

    if (parsed is not JsonObject root ||
        root["ops"] is not JsonArray opsArr ||
        opsArr.Count == 0 ||
        !opsArr.All(item => item is JsonObject))
    {
        return Results.BadRequest(new { error = "Expected a non-empty list of A2UI operations in ops." });
    }

    var ops = opsArr.OfType<JsonObject>().ToList();
    var compCount = ops.Sum(op =>
        (op["createSurface"]?["components"] as JsonArray)?.Count ?? 0) +
        ops.Sum(op => (op["updateComponents"]?["components"] as JsonArray)?.Count ?? 0);

    if (compCount > MaxExpressComponents)
    {
        return Results.Json(
            new { error = $"The surface has more than {MaxExpressComponents} components to decompile here." },
            statusCode: StatusCodes.Status413PayloadTooLarge);
    }

    try
    {
        var (express, renamed) = catalogService.DecompileToExpress(ops);
        logger.LogInformation(
            "Decompiled {OpCount} A2UI operation(s) via /api/express ({ComponentCount} components, renamed={Renamed}, expressChars={ExpressChars})",
            ops.Count,
            compCount,
            renamed,
            express.Length);
        return Results.Json(new { express, renamed });
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Failed to decompile {OpCount} A2UI operation(s) via /api/express", ops.Count);
        return Results.UnprocessableEntity(new { error = ex.Message });
    }
});

// Forward everything else (Playground UI, /components, /watch, /_next/**, HMR WebSockets) to Next.js.
app.MapReverseProxy();

// Initialize CatalogService eagerly so catalog load diagnostics appear immediately on startup.
var startupCatalog = app.Services.GetRequiredService<CatalogService>();
app.Logger.LogInformation(
    "A2UI Playground .NET host ready: catalog={CatalogId} ({ComponentCount} components), model={Model}, frontendProxy={FrontendUrl}",
    startupCatalog.CatalogId,
    startupCatalog.Catalog.Components.Count,
    playgroundOptions.EffectiveModelName,
    playgroundOptions.FrontendUrl);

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
