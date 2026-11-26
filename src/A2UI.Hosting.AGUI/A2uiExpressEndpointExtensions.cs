using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace A2UI.Hosting.AGUI;

/// <summary>
/// Options controlling the <c>POST /api/express</c> decompilation endpoint.
/// </summary>
public sealed class A2uiExpressEndpointOptions
{
    public int MaxBodyBytes { get; set; } = 512 * 1024;
    public int MaxComponents { get; set; } = 200;
}

/// <summary>
/// Endpoint route builder extensions for mapping the A2UI JSON-to-Express decompilation endpoint.
/// </summary>
public static class A2uiExpressEndpointExtensions
{
    private const string LoggerCategory = "A2UI.Hosting.AGUI.ExpressEndpoint";

    /// <summary>
    /// Maps a <c>POST</c> endpoint (default <c>/api/express</c>) that accepts <c>{ "ops": [...] }</c>,
    /// normalizes non-identifier component IDs, and decompiles A2UI operations to Express DSL using
    /// <see cref="A2uiExpressDecompilerService"/> resolved from DI.
    /// </summary>
    public static RouteHandlerBuilder MapA2uiExpressEndpoint(
        this IEndpointRouteBuilder endpoints,
        string pattern = "/api/express",
        Action<A2uiExpressEndpointOptions>? configure = null) =>
        endpoints.MapA2uiExpressEndpoint(
            static sp => sp.GetRequiredService<A2uiExpressDecompilerService>(),
            pattern,
            configure);

    /// <summary>
    /// Maps a <c>POST</c> endpoint (default <c>/api/express</c>) using the specified
    /// <see cref="A2uiExpressDecompilerService"/> instance.
    /// </summary>
    public static RouteHandlerBuilder MapA2uiExpressEndpoint(
        this IEndpointRouteBuilder endpoints,
        A2uiExpressDecompilerService decompilerService,
        string pattern = "/api/express",
        Action<A2uiExpressEndpointOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(decompilerService);
        return endpoints.MapA2uiExpressEndpoint(_ => decompilerService, pattern, configure);
    }

    /// <summary>
    /// Maps a <c>POST</c> endpoint (default <c>/api/express</c>) using a custom service resolver for
    /// <see cref="A2uiExpressDecompilerService"/>.
    /// </summary>
    public static RouteHandlerBuilder MapA2uiExpressEndpoint(
        this IEndpointRouteBuilder endpoints,
        Func<IServiceProvider, A2uiExpressDecompilerService> decompilerResolver,
        string pattern = "/api/express",
        Action<A2uiExpressEndpointOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(decompilerResolver);
        return endpoints.MapA2uiExpressEndpoint(
            (sp, _, _) => decompilerResolver(sp),
            pattern,
            configure);
    }

    /// <summary>
    /// Maps a <c>POST</c> endpoint (default <c>/api/express</c>) using a request-aware resolver for
    /// <see cref="A2uiExpressDecompilerService"/> that receives the <see cref="HttpContext"/> and parsed operations.
    /// </summary>
    public static RouteHandlerBuilder MapA2uiExpressEndpoint(
        this IEndpointRouteBuilder endpoints,
        Func<IServiceProvider, HttpContext, IReadOnlyList<JsonObject>, A2uiExpressDecompilerService> decompilerResolver,
        string pattern = "/api/express",
        Action<A2uiExpressEndpointOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(decompilerResolver);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        var options = new A2uiExpressEndpointOptions();
        configure?.Invoke(options);

        return endpoints.MapPost(pattern, async (HttpContext httpContext) =>
        {
            var request = httpContext.Request;
            var logger = httpContext.RequestServices
                .GetService<ILoggerFactory>()
                ?.CreateLogger(LoggerCategory);

            if (request.ContentLength > options.MaxBodyBytes)
            {
                return Results.Json(
                    new { error = "The surface is too large to decompile here." },
                    statusCode: StatusCodes.Status413PayloadTooLarge);
            }

            using var ms = new MemoryStream();
            var buffer = new byte[8192];
            var totalRead = 0;
            int read;
            while ((read = await request.Body.ReadAsync(buffer, httpContext.RequestAborted)) > 0)
            {
                totalRead += read;
                if (totalRead > options.MaxBodyBytes)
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
            var compCount = ops.Sum(op => (op["createSurface"]?["components"] as JsonArray)?.Count ?? 0) +
                ops.Sum(op => (op["updateComponents"]?["components"] as JsonArray)?.Count ?? 0);

            if (compCount > options.MaxComponents)
            {
                return Results.Json(
                    new { error = $"The surface has more than {options.MaxComponents} components to decompile here." },
                    statusCode: StatusCodes.Status413PayloadTooLarge);
            }

            try
            {
                var decompilerService = decompilerResolver(httpContext.RequestServices, httpContext, ops);
                var result = decompilerService.Decompile(ops);
                logger?.LogInformation(
                    "Decompiled {OpCount} A2UI operation(s) via {Path} ({ComponentCount} components, renamed={Renamed}, expressChars={ExpressChars})",
                    ops.Count,
                    pattern,
                    compCount,
                    result.Renamed,
                    result.Express.Length);
                return Results.Json(new { express = result.Express, renamed = result.Renamed });
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Failed to decompile {OpCount} A2UI operation(s) via {Path}", ops.Count, pattern);
                return Results.UnprocessableEntity(new { error = ex.Message });
            }
        });
    }
}
