using System.ClientModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using A2UI.Hosting.AGUI;
using A2UI.Hosting.CopilotKit;
using A2uiPlayground.Sample;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.FileProviders;
using OpenAI;
using Yarp.ReverseProxy.Configuration;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var playgroundOptions = PlaygroundOptions.FromConfiguration(builder.Configuration);
var useStaticFrontend = playgroundOptions.ShouldUseStaticFrontend(builder.Environment, out var staticRootPath);
if (useStaticFrontend && string.IsNullOrEmpty(staticRootPath))
{
    throw new DirectoryNotFoundException(
        "Static playground frontend mode was requested, but no static export directory was found. " +
        "Run 'pnpm build:static' in samples/A2UI.Playground/ClientApp or set PLAYGROUND_STATIC_PATH.");
}

builder.Services.AddSingleton(playgroundOptions);
builder.Services.AddSingleton<PlaygroundSpanTracker>();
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

if (!useStaticFrontend)
{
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
}

var app = builder.Build();

// Preserve incoming "role": "activity" surface snapshots before MapAGUIServer runs
// (AGUI.Abstractions 1.0.0 throws on role "activity" in MapChatRole).
app.UseAguiActivityMessageCompatibility("/api/copilotkit/agent/default/run");

// Standard Microsoft Agent Framework AG-UI endpoint powering the Playground frontend.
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

// Model availability picker: reflects the configured .NET IChatClient model instead of hardcoded slots.
app.MapGet("/api/models", (PlaygroundOptions opts, HttpResponse response) =>
{
    response.Headers.CacheControl = "no-store";
    var configured = opts.IsModelConfigured;
    var id = configured ? opts.EffectiveModelName : "unconfigured";
    var label = configured ? opts.EffectiveModelName : "Model not configured";
    var note = configured
        ? opts.EndpointDisplay ?? "OpenAI-compatible (.NET)"
        : "Missing OPENAI_* configuration";
    var reason = configured
        ? (string?)null
        : "Set OPENAI_ENDPOINT, OPENAI_MODEL, and OPENAI_API_KEY in user secrets or environment variables.";

    var models = new object[]
    {
        new
        {
            id,
            label,
            note,
            available = configured,
            reason,
        },
    };

    return Results.Json(new
    {
        defaultModel = id,
        models,
    });
});

// Catalog & PromptSnippet inspector endpoint powering the playground's Catalog / Prompt drawer.
app.MapGet("/api/catalog", (CatalogService catalogService, HttpResponse response) =>
{
    response.Headers.CacheControl = "no-store";
    return Results.Json(catalogService.GetCatalogInspection());
});

// A2UI 1.0 JSON -> A2UI.SourceGenerator / PlaygroundCatalog C# builder code formatter.
app.MapPost("/api/csharp", async (HttpContext httpContext, CatalogService catalogService) =>
{
    const int MaxBodyBytes = 512 * 1024;
    const int MaxComponents = 200;

    var request = httpContext.Request;
    if (request.ContentLength > MaxBodyBytes)
    {
        return Results.Json(
            new { error = "The surface is too large to format as C# here." },
            statusCode: StatusCodes.Status413PayloadTooLarge);
    }

    using var ms = new MemoryStream();
    var buffer = new byte[8192];
    var totalRead = 0;
    int read;
    while ((read = await request.Body.ReadAsync(buffer, httpContext.RequestAborted)) > 0)
    {
        totalRead += read;
        if (totalRead > MaxBodyBytes)
        {
            return Results.Json(
                new { error = "The surface is too large to format as C# here." },
                statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        ms.Write(buffer, 0, read);
    }

    System.Text.Json.Nodes.JsonNode? parsed;
    try
    {
        parsed = System.Text.Json.Nodes.JsonNode.Parse(ms.ToArray());
    }
    catch (JsonException)
    {
        return Results.BadRequest(new { error = "Expected JSON: { ops: [...] }" });
    }

    if (parsed is not System.Text.Json.Nodes.JsonObject root ||
        root["ops"] is not System.Text.Json.Nodes.JsonArray opsArr ||
        opsArr.Count == 0 ||
        !opsArr.All(item => item is System.Text.Json.Nodes.JsonObject))
    {
        return Results.BadRequest(new { error = "Expected a non-empty list of A2UI operations in ops." });
    }

    var ops = opsArr.OfType<System.Text.Json.Nodes.JsonObject>().ToList();
    var compCount = ops.Sum(op => (op["createSurface"]?["components"] as System.Text.Json.Nodes.JsonArray)?.Count ?? 0) +
        ops.Sum(op => (op["updateComponents"]?["components"] as System.Text.Json.Nodes.JsonArray)?.Count ?? 0);

    if (compCount > MaxComponents)
    {
        return Results.Json(
            new { error = $"The surface has more than {MaxComponents} components to format here." },
            statusCode: StatusCodes.Status413PayloadTooLarge);
    }

    try
    {
        var formatted = CSharpSurfaceFormatter.Format(ops, catalogService.Catalog);
        return Results.Json(new
        {
            code = formatted.Code,
            surfaceId = formatted.SurfaceId,
            componentCount = formatted.ComponentCount,
        });
    }
    catch (Exception ex)
    {
        return Results.UnprocessableEntity(new { error = ex.Message });
    }
});

// A2UI 1.0 JSON -> Express decompiler endpoint powering the Playground's JSON/Express inspector tab.
app.MapA2uiExpressEndpoint(sp => sp.GetRequiredService<CatalogService>().DecompilerService);

// Aspire ServiceDefaults health endpoints (/health, /alive in Development) before YARP catch-all.
app.MapDefaultEndpoints();

if (useStaticFrontend)
{
    var normalizedStaticRoot = Path.GetFullPath(staticRootPath!);
    var normalizedStaticRootPrefix = normalizedStaticRoot.EndsWith(Path.DirectorySeparatorChar)
        ? normalizedStaticRoot
        : normalizedStaticRoot + Path.DirectorySeparatorChar;
    var staticFileProvider = new PhysicalFileProvider(normalizedStaticRoot);
    app.Lifetime.ApplicationStopped.Register(staticFileProvider.Dispose);

    app.UseWhen(
        context => context.GetEndpoint() is null,
        staticApp =>
        {
            staticApp.Use(async (context, next) =>
            {
                if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
                {
                    await next();
                    return;
                }

                var requestPath = context.Request.Path.Value ?? "/";
                if (string.Equals(requestPath.TrimEnd('/'), "/build", StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.Redirect("/watch", permanent: true);
                    return;
                }

                if (!string.Equals(requestPath, "/", StringComparison.Ordinal) &&
                    !requestPath.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) &&
                    !Path.HasExtension(requestPath))
                {
                    var trimmed = requestPath.Trim('/');
                    if (trimmed.Length > 0)
                    {
                        var candidate = Path.GetFullPath(
                            Path.Combine(normalizedStaticRoot, trimmed.Replace('/', Path.DirectorySeparatorChar) + ".html"));
                        if (candidate.StartsWith(normalizedStaticRootPrefix, StringComparison.OrdinalIgnoreCase) &&
                            File.Exists(candidate))
                        {
                            context.Request.Path = "/" + trimmed + ".html";
                        }
                    }
                }

                await next();
            });

            staticApp.UseDefaultFiles(new DefaultFilesOptions
            {
                FileProvider = staticFileProvider,
            });

            staticApp.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = staticFileProvider,
                OnPrepareResponse = ctx => ApplyStaticSecurityHeaders(ctx.Context.Response.Headers),
            });

            staticApp.Run(async context =>
            {
                if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }

                var notFoundPage = Path.Combine(normalizedStaticRoot, "404.html");
                if (File.Exists(notFoundPage))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    context.Response.ContentType = "text/html; charset=utf-8";
                    ApplyStaticSecurityHeaders(context.Response.Headers);
                    await context.Response.SendFileAsync(notFoundPage, context.RequestAborted);
                    return;
                }

                context.Response.StatusCode = StatusCodes.Status404NotFound;
            });
        });
}
else
{
    // Forward everything else (Playground UI, /components, /watch, /_next/**, HMR WebSockets) to Next.js.
    app.MapReverseProxy();
}

// Initialize CatalogService eagerly once the host has started (so OpenTelemetry listeners
// registered by AddServiceDefaults are already active) so catalog load diagnostics are captured.
app.Lifetime.ApplicationStarted.Register(() =>
{
    var startupCatalog = app.Services.GetRequiredService<CatalogService>();
    app.Logger.LogInformation(
        "A2UI Playground .NET host ready: catalog={CatalogId} ({ComponentCount} components), model={Model}, frontend={FrontendTarget}",
        startupCatalog.CatalogId,
        startupCatalog.Catalog.Components.Count,
        playgroundOptions.EffectiveModelName,
        useStaticFrontend ? $"static:{staticRootPath}" : playgroundOptions.FrontendUrl);
});

app.Run();

static void ApplyStaticSecurityHeaders(IHeaderDictionary headers)
{
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Content-Security-Policy"] = "frame-ancestors 'self'";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
}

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
