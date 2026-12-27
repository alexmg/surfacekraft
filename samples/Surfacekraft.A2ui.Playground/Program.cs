using System.Text.Json;
using System.Text.Json.Serialization;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Catalogs;
using Surfacekraft.A2ui.Playground.CodeAnalyzer;
using Surfacekraft.A2ui.Playground.Configuration;
using Surfacekraft.A2ui.Playground.Mcp;
using Surfacekraft.A2ui.Playground.Providers;
using Surfacekraft.A2ui.Playground.Telemetry;
using Surfacekraft.A2ui.ServiceDefaults;
using Surfacekraft.McpApps;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.FileProviders;
using Yarp.ReverseProxy.Configuration;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var playgroundOptions = PlaygroundOptions.FromConfiguration(builder.Configuration);
var useStaticFrontend = playgroundOptions.ShouldUseStaticFrontend(builder.Environment, out var staticRootPath);
if (useStaticFrontend && string.IsNullOrEmpty(staticRootPath))
{
    throw new DirectoryNotFoundException(
        "Static playground frontend mode was requested, but no static export directory was found. " +
        "Run 'pnpm build:static' in samples/Surfacekraft.A2ui.Playground/ClientApp or set PLAYGROUND_STATIC_PATH.");
}

builder.Services.AddSingleton(playgroundOptions);
builder.Services.AddSingleton<PlaygroundSpanTracker>();
builder.Services.AddSingleton<CatalogService>();
builder.Services.AddHostedService<CatalogStartupHostedService>();
builder.Services.AddSingleton<GliderMcpService>();
builder.Services.AddSingleton<ICodeAnalyzerMcpService>(sp => sp.GetRequiredService<GliderMcpService>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<GliderMcpService>());
builder.Services.AddSingleton<IMcpClientFactory, McpClientFactory>();
builder.Services.AddSingleton<McpServerRegistryService>();
builder.Services.AddSingleton<IMcpServerRegistry>(sp => sp.GetRequiredService<McpServerRegistryService>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<McpServerRegistryService>());
builder.Services.AddSingleton<ModelProviderClientFactory>();
builder.Services.AddSingleton<ModelProviderRegistryService>();
builder.Services.AddSingleton<IModelProviderRegistry>(sp => sp.GetRequiredService<ModelProviderRegistryService>());
builder.Services.AddA2uiAguiHosting();
builder.Services.AddMcpAppsHosting();
builder.Services.AddSingleton<IMcpAppHostBackend>(sp => sp.GetRequiredService<McpServerRegistryService>());

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.Services.AddSingleton<IChatClient, ModelProviderRoutingChatClient>();

builder.Services.AddSingleton<A2uiPlaygroundAgent>();
builder.Services.AddSingleton<PlaygroundIntelligentUiAgent>();
builder.Services.AddSingleton<McpAppAguiBridgeAgent>(sp =>
    new McpAppAguiBridgeAgent(sp.GetRequiredService<PlaygroundIntelligentUiAgent>()));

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
app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");

// Standard Microsoft Agent Framework AG-UI endpoint powering the Playground frontend
// (hybrid IntelligentUiAguiAgent + McpAppAguiBridgeAgent: A2UI, Intelligent UI widgets, automatic routing, and MCP Apps).
app.MapAGUIServer(
    "/api/agui/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<McpAppAguiBridgeAgent>());

// Mediated MCP Apps host endpoints (/api/mcp-apps/resource, /api/mcp-apps/tools/call, /api/mcp-apps/resources/read).
app.MapMcpAppHostEndpoints();

// AG-UI companion endpoints (/info, /agent/{id}/connect, /agent/{id}/stop/{threadId})
app.MapGet("/api/agui/info", () => Results.Json(new
{
    version = "1.0-agui",
    agents = new Dictionary<string, object>
    {
        ["default"] = new
        {
            name = "default",
            description = "Surfacekraft Playground .NET Agent (A2UI + Open Intelligent UI + MCP Apps)",
            className = nameof(PlaygroundIntelligentUiAgent),
        },
    },
    audioFileTranscriptionEnabled = false,
    a2uiEnabled = true,
    a2ui = new { enabled = true },
    openGenerativeUIEnabled = true,
    mcpAppsEnabled = true,
}));

app.MapPost("/api/agui/agent/{agentId}/connect", async (string agentId, HttpContext ctx) =>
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

app.MapPost("/api/agui/agent/{agentId}/stop/{threadId}", async (
    string agentId,
    string threadId,
    HttpRequest request) =>
{
    if (!string.Equals(agentId, "default", StringComparison.Ordinal))
    {
        return Results.NotFound(new { error = $"Agent '{agentId}' not found." });
    }

    const int MaxBodyBytes = 16 * 1024;
    if (request.ContentLength > MaxBodyBytes)
    {
        return Results.Json(
            new { error = "Stop request body too large." },
            statusCode: StatusCodes.Status413PayloadTooLarge);
    }

    string? runId = null;
    string raw;
    using (var ms = new MemoryStream())
    {
        var buffer = new byte[4096];
        var totalRead = 0;
        int read;
        while ((read = await request.Body.ReadAsync(buffer, request.HttpContext.RequestAborted)) > 0)
        {
            totalRead += read;
            if (totalRead > MaxBodyBytes)
            {
                return Results.Json(
                    new { error = "Stop request body too large." },
                    statusCode: StatusCodes.Status413PayloadTooLarge);
            }

            ms.Write(buffer, 0, read);
        }

        ms.Position = 0;
        using var reader = new StreamReader(ms);
        raw = (await reader.ReadToEndAsync(request.HttpContext.RequestAborted)).Trim();
    }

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

                if (prop.Value.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(prop.Value.GetString()))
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

    var registry = request.HttpContext.RequestServices.GetRequiredService<ActiveRunRegistry>();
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

// Model availability picker & runtime model provider management endpoints (/api/models, /api/providers/*).
app.MapModelProviderEndpoints();

// Catalog & PromptSnippet inspector endpoint powering the playground's Catalog / Prompt drawer.
app.MapGet("/api/catalog", (CatalogService catalogService, HttpResponse response) =>
{
    response.Headers.CacheControl = "no-store";
    return Results.Json(catalogService.GetCatalogInspection());
});

// Unified MCP server configuration, discovery, testing, and import endpoints.
app.MapMcpServerEndpoints();

// Code Analyzer MCP single-workspace inspection & lifecycle endpoints.
app.MapGet("/api/code-analyzer/workspace", async (
    ICodeAnalyzerMcpService analyzerService,
    HttpResponse response,
    CancellationToken ct) =>
{
    response.Headers.CacheControl = "no-store";
    var state = await analyzerService.GetWorkspaceStateAsync(ct);
    return Results.Json(SerializeWorkspaceState(state));
});

app.MapPost("/api/code-analyzer/workspace/load", async (
    HttpContext httpContext,
    ICodeAnalyzerMcpService analyzerService,
    CatalogService catalogService) =>
{
    LoadWorkspaceRequest? req;
    try
    {
        req = await httpContext.Request.ReadFromJsonAsync<LoadWorkspaceRequest>(httpContext.RequestAborted);
    }
    catch (JsonException)
    {
        return Results.BadRequest(new { error = "Expected JSON: { path, includeProjects? }" });
    }

    if (req is null || string.IsNullOrWhiteSpace(req.Path))
    {
        return Results.BadRequest(new { error = "Workspace path is required." });
    }

    var fullPath = Path.GetFullPath(req.Path.Trim());
    if (!File.Exists(fullPath))
    {
        return Results.BadRequest(new { error = $"Workspace file not found: {fullPath}" });
    }

    var ext = Path.GetExtension(fullPath);
    if (!string.Equals(ext, ".sln", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(ext, ".slnx", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(ext, ".csproj", StringComparison.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new { error = "Only .sln, .slnx, and .csproj files are supported." });
    }

    var ct = httpContext.RequestAborted;
    var scan = analyzerService.ScanSolutionManifest(fullPath);
    var surfaceId = $"code-analyzer-load-{Guid.NewGuid().ToString("N")[..6]}";
    var fileName = Path.GetFileName(fullPath);

    return await StreamWorkspaceOperationAsync(
        httpContext.Response,
        catalogService,
        surfaceId,
        title: $"Loading {fileName}",
        subtitle: fullPath,
        targetName: fileName,
        scannedCount: scan.ProjectCount,
        step1Desc: scan.ProjectCount > 0 ? $"{scan.ProjectCount} projects discovered" : "Ready",
        step2DescInitial: "Opening Roslyn MSBuild workspace",
        operation: () => analyzerService.LoadWorkspaceAsync(fullPath, req.IncludeProjects ?? true, ct),
        ct);
});

app.MapPost("/api/code-analyzer/workspace/reload", async (
    HttpContext httpContext,
    ICodeAnalyzerMcpService analyzerService,
    CatalogService catalogService) =>
{
    ReloadWorkspaceRequest? req = null;
    if (httpContext.Request.ContentLength is > 0)
    {
        try
        {
            req = await httpContext.Request.ReadFromJsonAsync<ReloadWorkspaceRequest>(httpContext.RequestAborted);
        }
        catch (JsonException)
        {
            return Results.BadRequest(new { error = "Expected JSON: { includeProjects? }" });
        }
    }

    var ct = httpContext.RequestAborted;
    var activePath = analyzerService.ActiveWorkspacePath;
    var fileName = string.IsNullOrWhiteSpace(activePath) ? "workspace" : Path.GetFileName(activePath);
    var scanCount = !string.IsNullOrWhiteSpace(activePath)
        ? analyzerService.ScanSolutionManifest(activePath).ProjectCount
        : 0;
    var surfaceId = $"code-analyzer-reload-{Guid.NewGuid().ToString("N")[..6]}";

    return await StreamWorkspaceOperationAsync(
        httpContext.Response,
        catalogService,
        surfaceId,
        title: $"Reloading {fileName}",
        subtitle: activePath,
        targetName: fileName,
        scannedCount: scanCount,
        step1Desc: scanCount > 0 ? $"{scanCount} projects in manifest" : "Checking workspace",
        step2DescInitial: "Reloading Roslyn workspace compilations",
        operation: () => analyzerService.ReloadWorkspaceAsync(req?.IncludeProjects ?? true, ct),
        ct);
});

app.MapPost("/api/code-analyzer/workspace/unload", async (
    ICodeAnalyzerMcpService analyzerService,
    CancellationToken ct) =>
{
    var result = await analyzerService.UnloadWorkspaceAsync(ct);
    return result.Success
        ? Results.Json(new { ok = true, state = SerializeWorkspaceState(result.State) })
        : Results.UnprocessableEntity(new { ok = false, error = result.Error, state = SerializeWorkspaceState(result.State) });
});

// A2UI 1.0 JSON -> Surfacekraft.A2ui.SourceGenerator fluent C# builder code formatter.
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

// Aspire ServiceDefaults health endpoints (/health, /alive in Development) before the frontend catch-all.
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
                else if (!requestPath.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) &&
                         requestPath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) &&
                         TryResolveNestedNextRscPath(requestPath, normalizedStaticRoot, normalizedStaticRootPrefix, out var rewrittenRscPath))
                {
                    context.Request.Path = rewrittenRscPath;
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

app.Run();

static void ApplyStaticSecurityHeaders(IHeaderDictionary headers)
{
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Content-Security-Policy"] = "frame-ancestors 'self'";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
}

static bool TryResolveNestedNextRscPath(
    string requestPath,
    string normalizedStaticRoot,
    string normalizedStaticRootPrefix,
    out string rewrittenPath)
{
    rewrittenPath = string.Empty;
    var trimmed = requestPath.Trim('/');
    if (string.IsNullOrEmpty(trimmed))
    {
        return false;
    }

    var directCandidate = Path.GetFullPath(
        Path.Combine(normalizedStaticRoot, trimmed.Replace('/', Path.DirectorySeparatorChar)));
    if (directCandidate.StartsWith(normalizedStaticRootPrefix, StringComparison.OrdinalIgnoreCase) &&
        File.Exists(directCandidate))
    {
        return false;
    }

    var lastSlash = trimmed.LastIndexOf('/');
    var dir = lastSlash >= 0 ? trimmed[..lastSlash] : string.Empty;
    var file = lastSlash >= 0 ? trimmed[(lastSlash + 1)..] : trimmed;

    const string nextPrefix = "__next.";
    const string txtSuffix = ".txt";
    if (!file.StartsWith(nextPrefix, StringComparison.Ordinal) ||
        !file.EndsWith(txtSuffix, StringComparison.OrdinalIgnoreCase) ||
        file.Length <= nextPrefix.Length + txtSuffix.Length)
    {
        return false;
    }

    var body = file[nextPrefix.Length..^txtSuffix.Length];
    var parts = body.Split('.', StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length < 2)
    {
        return false;
    }

    var relativeSegments = new List<string>();
    if (!string.IsNullOrEmpty(dir))
    {
        foreach (var seg in dir.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (seg is "." or ".." || seg.Contains('\\'))
            {
                return false;
            }

            relativeSegments.Add(seg);
        }
    }

    for (var i = 0; i < parts.Length; i++)
    {
        var part = parts[i];
        if (part is "." or ".." || part.Contains('/') || part.Contains('\\'))
        {
            return false;
        }

        if (i == 0)
        {
            relativeSegments.Add(nextPrefix + part);
        }
        else if (i == parts.Length - 1)
        {
            relativeSegments.Add(part + txtSuffix);
        }
        else
        {
            relativeSegments.Add(part);
        }
    }

    var nestedCandidate = Path.GetFullPath(Path.Combine([normalizedStaticRoot, .. relativeSegments]));
    if (!nestedCandidate.StartsWith(normalizedStaticRootPrefix, StringComparison.OrdinalIgnoreCase) ||
        !File.Exists(nestedCandidate))
    {
        return false;
    }

    rewrittenPath = "/" + string.Join('/', relativeSegments);
    return true;
}

static async Task<IResult> StreamWorkspaceOperationAsync(
    HttpResponse response,
    CatalogService catalogService,
    string surfaceId,
    string title,
    string? subtitle,
    string targetName,
    int scannedCount,
    string step1Desc,
    string step2DescInitial,
    Func<Task<CodeAnalyzerOperationResult>> operation,
    CancellationToken ct)
{
    response.Headers.ContentType = "text/event-stream; charset=utf-8";
    response.Headers.CacheControl = "no-cache";

    static IReadOnlyList<(string Title, string Status, string? Time, string? Description)> BuildSteps(
        string step1,
        string step2Status,
        string? step2Desc,
        string step3Status,
        string? step3Desc) =>
    [
        ("Scan manifest", "done", "0ms", step1),
        ("Load MSBuild workspace", step2Status, null, step2Desc),
        ("Warm up compilations & watcher", step3Status, null, step3Desc),
    ];

    var initialDetails = new (string Label, object Value, string? Hint)[]
    {
        ("Target", targetName, null),
        ("Projects", scannedCount > 0 ? scannedCount : "Scanning", null),
    };

    var (components, dataModel) = catalogService.BuildOperationProgressSurface(
        surfaceId: surfaceId,
        title: title,
        subtitle: subtitle,
        status: "Loading",
        percent: 12,
        phase: $"Opening {targetName}",
        elapsed: "0.0s",
        details: initialDetails,
        steps: BuildSteps(step1Desc, "current", step2DescInitial, "upcoming", null));

    var createOp = new System.Text.Json.Nodes.JsonObject
    {
        ["version"] = A2uiSurfaceEmitter.A2uiVersion,
        ["createSurface"] = new System.Text.Json.Nodes.JsonObject
        {
            ["surfaceId"] = surfaceId,
            ["catalogId"] = CatalogService.CodeAnalyzerCatalogId,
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

    var sw = System.Diagnostics.Stopwatch.StartNew();
    var opTask = operation();

    while (!opTask.IsCompleted && !ct.IsCancellationRequested)
    {
        var delayTask = Task.Delay(300, ct);
        await Task.WhenAny(opTask, delayTask).ConfigureAwait(false);
        if (opTask.IsCompleted || ct.IsCancellationRequested)
        {
            break;
        }

        var elapsedSec = sw.Elapsed.TotalSeconds;
        var pct = Math.Min(92, 18 + 74 * (1 - Math.Exp(-elapsedSec / 6.0)));
        var tickModel = CatalogService.BuildOperationProgressDataModel(
            status: "Loading",
            percent: Math.Round(pct),
            phase: $"Loading {targetName} into Roslyn workspace",
            elapsed: $"{elapsedSec:0.0}s",
            details: initialDetails,
            steps: BuildSteps(step1Desc, "current", $"Elapsed {elapsedSec:0.0}s", "upcoming", null));
        await WriteSseAsync(new
        {
            type = "a2ui",
            surfaceId,
            status = "streaming",
            op = BuildUpdateDataModelOp(surfaceId, tickModel),
        });
    }

    var result = await opTask;
    var totalElapsedSec = sw.Elapsed.TotalSeconds;

    if (result.Success)
    {
        var loadedCount = result.State.ActiveWorkspace?.ProjectCount ?? scannedCount;
        var watcherDesc = result.State.FileWatcherEnabled
            ? $"Watcher {result.State.FileWatcherState ?? "active"}"
            : "File watcher disabled";
        var doneDetails = new (string Label, object Value, string? Hint)[]
        {
            ("Target", targetName, null),
            ("Projects", loadedCount, null),
        };
        var doneModel = CatalogService.BuildOperationProgressDataModel(
            status: "Ready",
            percent: 100,
            phase: $"Loaded {loadedCount} projects",
            elapsed: $"{totalElapsedSec:0.0}s",
            details: doneDetails,
            steps: BuildSteps(
                step1Desc,
                "done",
                $"{loadedCount} projects compiled",
                "done",
                watcherDesc));
        await WriteSseAsync(new
        {
            type = "a2ui",
            surfaceId,
            status = "ready",
            op = BuildUpdateDataModelOp(surfaceId, doneModel),
        });
    }
    else
    {
        var errMsg = result.Error ?? "Workspace operation failed.";
        var failModel = CatalogService.BuildOperationProgressDataModel(
            status: "Failed",
            percent: 100,
            phase: errMsg,
            elapsed: $"{totalElapsedSec:0.0}s",
            details: initialDetails,
            steps: BuildSteps(step1Desc, "done", errMsg, "upcoming", null));
        await WriteSseAsync(new
        {
            type = "a2ui",
            surfaceId,
            status = "ready",
            op = BuildUpdateDataModelOp(surfaceId, failModel),
        });
    }

    await WriteSseAsync(new
    {
        type = "result",
        ok = result.Success,
        error = result.Error,
        state = SerializeWorkspaceState(result.State),
    });
    return Results.Empty;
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

static object SerializeWorkspaceState(CodeAnalyzerWorkspaceState state) =>
    new
    {
        status = state.Status.ToString().ToLowerInvariant(),
        statusMessage = state.StatusMessage,
        defaultSolutionPath = state.DefaultSolutionPath,
        activeWorkspace = state.ActiveWorkspace is null
            ? null
            : new
            {
                name = state.ActiveWorkspace.Name,
                path = state.ActiveWorkspace.Path,
                solutionRoot = state.ActiveWorkspace.SolutionRoot,
                projectCount = state.ActiveWorkspace.ProjectCount,
                projects = state.ActiveWorkspace.Projects,
                sdkStyleCount = state.ActiveWorkspace.SdkStyleCount,
                legacyCount = state.ActiveWorkspace.LegacyCount,
            },
        fileWatcherEnabled = state.FileWatcherEnabled,
        fileWatcherState = state.FileWatcherState,
        providerName = state.ProviderName,
    };

public partial class Program;
