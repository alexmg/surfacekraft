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
builder.Services.AddSingleton<RoslynCodeLensMcpService>();
builder.Services.AddSingleton<IRoslynCodeLensService>(sp => sp.GetRequiredService<RoslynCodeLensMcpService>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<RoslynCodeLensMcpService>());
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
        .UseFunctionInvocation(loggerFactory: loggerFactory, configure: fi =>
        {
            fi.MaximumIterationsPerRequest = 12;
        })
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

// Roslyn CodeLens MCP workspace & solution switching endpoints.
app.MapGet("/api/codelens/solutions", async (
    IRoslynCodeLensService codeLensService,
    HttpResponse response,
    CancellationToken ct) =>
{
    response.Headers.CacheControl = "no-store";
    var state = await codeLensService.GetSolutionStateAsync(ct);
    return Results.Json(SerializeSolutionState(state));
});

app.MapPost("/api/codelens/solutions/load", async (
    HttpContext httpContext,
    IRoslynCodeLensService codeLensService,
    CatalogService catalogService) =>
{
    LoadSolutionRequest? req;
    try
    {
        req = await httpContext.Request.ReadFromJsonAsync<LoadSolutionRequest>(httpContext.RequestAborted);
    }
    catch (JsonException)
    {
        return Results.BadRequest(new { error = "Expected JSON: { path, include?, rootProjects? }" });
    }

    if (req is null || string.IsNullOrWhiteSpace(req.Path))
    {
        return Results.BadRequest(new { error = "Solution path is required." });
    }

    var fullPath = Path.GetFullPath(req.Path.Trim());
    if (!File.Exists(fullPath))
    {
        return Results.BadRequest(new { error = $"Solution file not found: {fullPath}" });
    }

    var ext = Path.GetExtension(fullPath);
    if (!string.Equals(ext, ".sln", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(ext, ".slnx", StringComparison.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new { error = "Only .sln and .slnx files are supported." });
    }

    var response = httpContext.Response;
    response.Headers.ContentType = "text/event-stream; charset=utf-8";
    response.Headers.CacheControl = "no-cache";
    var ct = httpContext.RequestAborted;

    var scan = codeLensService.ScanSolutionManifest(fullPath);
    var surfaceId = $"codelens-load-{Guid.NewGuid().ToString("N")[..6]}";
    var fileName = Path.GetFileName(fullPath);

    static IReadOnlyList<(string Title, string Status, string? Time, string? Description)> BuildSteps(
        int scannedCount,
        string step2Status,
        string? step2Desc,
        string step3Status,
        string? step3Desc) =>
    [
        ("Scan manifest", "done", "0ms", scannedCount > 0 ? $"{scannedCount} projects discovered" : "Ready"),
        ("Load MSBuild workspace", step2Status, null, step2Desc),
        ("Check analyzer trust", step3Status, null, step3Desc),
    ];

    var initialDetails = new (string Label, object Value, string? Hint)[]
    {
        ("Target", fileName, null),
        ("Projects", scan.ProjectCount > 0 ? scan.ProjectCount : "Scanning", null),
    };

    var (components, dataModel) = catalogService.BuildOperationProgressSurface(
        surfaceId: surfaceId,
        title: $"Loading {fileName}",
        subtitle: fullPath,
        status: "Loading",
        percent: 12,
        phase: "Opening Roslyn workspace",
        elapsed: "0.0s",
        details: initialDetails,
        steps: BuildSteps(scan.ProjectCount, "current", "Invoking Roslyn workspace loader", "upcoming", null));

    var createOp = new System.Text.Json.Nodes.JsonObject
    {
        ["version"] = A2uiSurfaceEmitter.A2uiVersion,
        ["createSurface"] = new System.Text.Json.Nodes.JsonObject
        {
            ["surfaceId"] = surfaceId,
            ["catalogId"] = CatalogService.CodeLensCatalogId,
            ["components"] = new System.Text.Json.Nodes.JsonArray(components.Select(c => c.DeepClone()).ToArray()),
            ["dataModel"] = dataModel.DeepClone(),
        },
    };

    async Task WriteSseAsync(object payload)
    {
        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await response.WriteAsync($"data: {json}\n\n", ct);
        await response.Body.FlushAsync(ct);
    }

    await WriteSseAsync(new
    {
        type = "a2ui",
        surfaceId,
        status = "streaming",
        op = createOp,
    });

    var startResult = await codeLensService.StartLoadSolutionAsync(fullPath, req.Include, req.RootProjects, ct);
    if (!startResult.Started)
    {
        var errMsg = startResult.Error ?? "Could not start solution load.";
        var errModel = CatalogService.BuildOperationProgressDataModel(
            status: "Failed",
            percent: 100,
            phase: errMsg,
            elapsed: "0.0s",
            details: initialDetails,
            steps: BuildSteps(scan.ProjectCount, "done", errMsg, "upcoming", null));
        await WriteSseAsync(new
        {
            type = "a2ui",
            surfaceId,
            status = "ready",
            op = BuildUpdateDataModelOp(surfaceId, errModel),
        });
        await WriteSseAsync(new
        {
            type = "result",
            ok = false,
            error = errMsg,
            state = SerializeSolutionState(startResult.State),
        });
        return Results.Empty;
    }

    CodeLensSolutionState finalState = startResult.State;
    string? finalError = null;
    var ok = true;

    if (!string.IsNullOrWhiteSpace(startResult.TaskId))
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!ct.IsCancellationRequested)
        {
            var poll = await codeLensService.GetTaskStatusAsync(startResult.TaskId, waitSeconds: 1, ct);
            var elapsedMs = poll.ElapsedMs > 0 ? poll.ElapsedMs : sw.ElapsedMilliseconds;
            var elapsedSec = elapsedMs / 1000.0;

            if (string.Equals(poll.Status, "Succeeded", StringComparison.OrdinalIgnoreCase))
            {
                finalState = await codeLensService.GetSolutionStateAsync(ct);
                var loadedCount = finalState.ActiveSolution?.ProjectCount ?? (poll.LoadedProjects > 0 ? poll.LoadedProjects : scan.ProjectCount);
                var trusted = finalState.ActiveSolution?.IsTrusted ?? poll.IsTrusted ?? false;
                var doneDetails = new (string Label, object Value, string? Hint)[]
                {
                    ("Target", fileName, null),
                    ("Projects", loadedCount, null),
                };
                var doneModel = CatalogService.BuildOperationProgressDataModel(
                    status: trusted ? "Ready" : "Untrusted",
                    percent: 100,
                    phase: $"Loaded {loadedCount} projects",
                    elapsed: $"{elapsedSec:0.0}s",
                    details: doneDetails,
                    steps: BuildSteps(
                        scan.ProjectCount,
                        "done",
                        $"{loadedCount} projects compiled",
                        "done",
                        trusted ? "Analyzers trusted" : "Confirmation required to run analyzers"));
                await WriteSseAsync(new
                {
                    type = "a2ui",
                    surfaceId,
                    status = "ready",
                    op = BuildUpdateDataModelOp(surfaceId, doneModel),
                });
                break;
            }

            if (string.Equals(poll.Status, "Failed", StringComparison.OrdinalIgnoreCase))
            {
                ok = false;
                finalError = poll.Error ?? poll.Message ?? "Solution load failed.";
                finalState = await codeLensService.GetSolutionStateAsync(ct);
                var failModel = CatalogService.BuildOperationProgressDataModel(
                    status: "Failed",
                    percent: 100,
                    phase: finalError,
                    elapsed: $"{elapsedSec:0.0}s",
                    details: initialDetails,
                    steps: BuildSteps(scan.ProjectCount, "done", finalError, "upcoming", null));
                await WriteSseAsync(new
                {
                    type = "a2ui",
                    surfaceId,
                    status = "ready",
                    op = BuildUpdateDataModelOp(surfaceId, failModel),
                });
                break;
            }

            // Asymptotic bounded progress (15% -> 92%) backed by real MCP get_task_status elapsedMs.
            var pct = Math.Min(92, 18 + 74 * (1 - Math.Exp(-elapsedSec / 6.0)));
            var tickModel = CatalogService.BuildOperationProgressDataModel(
                status: "Loading",
                percent: Math.Round(pct),
                phase: poll.Message ?? $"Loading {fileName} into Roslyn workspace",
                elapsed: $"{elapsedSec:0.0}s",
                details: initialDetails,
                steps: BuildSteps(scan.ProjectCount, "current", $"Elapsed {elapsedSec:0.0}s", "upcoming", null));
            await WriteSseAsync(new
            {
                type = "a2ui",
                surfaceId,
                status = "streaming",
                op = BuildUpdateDataModelOp(surfaceId, tickModel),
            });
        }
    }
    else
    {
        finalState = await codeLensService.GetSolutionStateAsync(ct);
        var loadedCount = finalState.ActiveSolution?.ProjectCount ?? scan.ProjectCount;
        var trusted = finalState.ActiveSolution?.IsTrusted ?? false;
        var readyModel = CatalogService.BuildOperationProgressDataModel(
            status: trusted ? "Ready" : "Untrusted",
            percent: 100,
            phase: $"Active ({loadedCount} projects)",
            elapsed: "0.1s",
            details: new (string Label, object Value, string? Hint)[]
            {
                ("Target", fileName, null),
                ("Projects", loadedCount, null),
            },
            steps: BuildSteps(scan.ProjectCount, "done", "Already loaded in workspace", "done", trusted ? "Analyzers trusted" : "Untrusted"));
        await WriteSseAsync(new
        {
            type = "a2ui",
            surfaceId,
            status = "ready",
            op = BuildUpdateDataModelOp(surfaceId, readyModel),
        });
    }

    await WriteSseAsync(new
    {
        type = "result",
        ok,
        error = finalError,
        state = SerializeSolutionState(finalState),
    });
    return Results.Empty;
});

app.MapPost("/api/codelens/solutions/active", async (
    SolutionNameRequest req,
    IRoslynCodeLensService codeLensService,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.NameOrPath))
    {
        return Results.BadRequest(new { error = "nameOrPath is required." });
    }

    var result = await codeLensService.SetActiveSolutionAsync(req.NameOrPath, ct);
    return result.Success
        ? Results.Json(new { ok = true, state = SerializeSolutionState(result.State) })
        : Results.UnprocessableEntity(new { ok = false, error = result.Error, state = SerializeSolutionState(result.State) });
});

app.MapPost("/api/codelens/solutions/unload", async (
    SolutionNameRequest req,
    IRoslynCodeLensService codeLensService,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.NameOrPath))
    {
        return Results.BadRequest(new { error = "nameOrPath is required." });
    }

    var result = await codeLensService.UnloadSolutionAsync(req.NameOrPath, ct);
    return result.Success
        ? Results.Json(new { ok = true, state = SerializeSolutionState(result.State) })
        : Results.UnprocessableEntity(new { ok = false, error = result.Error, state = SerializeSolutionState(result.State) });
});

app.MapPost("/api/codelens/solutions/trust", async (
    TrustSolutionRequest req,
    IRoslynCodeLensService codeLensService,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.Path))
    {
        return Results.BadRequest(new { error = "path is required." });
    }

    var result = await codeLensService.TrustSolutionAsync(req.Path, req.Scope ?? "session", ct);
    return result.Success
        ? Results.Json(new { ok = true, state = SerializeSolutionState(result.State) })
        : Results.UnprocessableEntity(new { ok = false, error = result.Error, state = SerializeSolutionState(result.State) });
});

// A2UI 1.0 JSON -> A2UI.SourceGenerator fluent C# builder code formatter.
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
        var requestedCatalogId = request.Query["catalogId"].FirstOrDefault();
        var profile = catalogService.ResolveProfileFromOps(ops, requestedCatalogId);
        var formatted = CSharpSurfaceFormatter.Format(ops, profile.Catalog, profile.CSharpCatalogClassName);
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
app.MapA2uiExpressEndpoint((sp, httpContext, ops) =>
    sp.GetRequiredService<CatalogService>()
        .ResolveDecompiler(httpContext.Request.Query["catalogId"].FirstOrDefault(), ops));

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

static System.Text.Json.Nodes.JsonObject BuildUpdateDataModelOp(
    string surfaceId,
    System.Text.Json.Nodes.JsonObject dataModel) =>
    new()
    {
        ["version"] = A2uiSurfaceEmitter.A2uiVersion,
        ["updateDataModel"] = new System.Text.Json.Nodes.JsonObject
        {
            ["surfaceId"] = surfaceId,
            ["path"] = "/",
            ["value"] = dataModel.DeepClone(),
        },
    };

static object SerializeSolutionState(CodeLensSolutionState state) =>
    new
    {
        status = state.Status.ToString().ToLowerInvariant(),
        statusMessage = state.StatusMessage,
        defaultSolutionPath = state.DefaultSolutionPath,
        activeSolution = state.ActiveSolution is null
            ? null
            : new
            {
                name = state.ActiveSolution.Name,
                path = state.ActiveSolution.Path,
                isActive = state.ActiveSolution.IsActive,
                isTrusted = state.ActiveSolution.IsTrusted,
                projectCount = state.ActiveSolution.ProjectCount,
                projects = state.ActiveSolution.Projects,
            },
        solutions = state.Solutions.Select(s => new
        {
            name = s.Name,
            path = s.Path,
            isActive = s.IsActive,
            isTrusted = s.IsTrusted,
            projectCount = s.ProjectCount,
            projects = s.Projects,
        }),
        trustedPaths = state.TrustedPaths,
    };

public partial class Program;

internal sealed record LoadSolutionRequest(
    string Path,
    IReadOnlyList<string>? Include = null,
    IReadOnlyList<string>? RootProjects = null);

internal sealed record SolutionNameRequest(string NameOrPath);

internal sealed record TrustSolutionRequest(string Path, string? Scope = null);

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
