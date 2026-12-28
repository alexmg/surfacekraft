using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// ASP.NET Core endpoint route builder extensions for server-mediated Open Intelligent UI
/// sandbox host functions (<c>GET {prefix}/functions</c> and <c>POST {prefix}/invoke</c>).
/// </summary>
public static class IntelligentUiSandboxEndpointExtensions
{
    /// <summary>Default route prefix for Intelligent UI sandbox host function endpoints.</summary>
    public const string DefaultRoutePrefix = "/api/intelligent-ui";

    /// <summary>
    /// Maps <c>GET {prefix}/functions</c> and <c>POST {prefix}/invoke</c> backed by
    /// <see cref="IntelligentUiHostFunctionRegistry"/> with deny-by-default authorization and
    /// single-use confirmation challenge tokens (bound to the caller's session) for non-read-only or destructive functions.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="routePrefix">The route prefix; defaults to <see cref="DefaultRoutePrefix"/>.</param>
    /// <param name="sessionKeyResolver">
    /// Optional resolver returning the caller's session key. Defaults to the authenticated user's identity,
    /// or <see langword="null"/> for anonymous callers.
    /// </param>
    public static IEndpointRouteBuilder MapIntelligentUiSandboxEndpoints(
        this IEndpointRouteBuilder endpoints,
        string routePrefix = DefaultRoutePrefix,
        Func<HttpContext, string?>? sessionKeyResolver = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var prefix = (string.IsNullOrWhiteSpace(routePrefix) ? DefaultRoutePrefix : routePrefix).TrimEnd('/');
        var fallbackRegistry = new IntelligentUiHostFunctionRegistry();
        var resolveSession = sessionKeyResolver ?? DefaultSessionKey;

        endpoints.MapGet($"{prefix}/functions", (RequestDelegate)(async ctx =>
        {
            var registry = ctx.RequestServices.GetService<IntelligentUiHostFunctionRegistry>() ?? fallbackRegistry;
            await WriteJsonAsync(
                ctx.Response,
                StatusCodes.Status200OK,
                new JsonObject
                {
                    ["functions"] = registry.BuildClientMetadata(),
                },
                ctx.RequestAborted).ConfigureAwait(false);
        }));

        endpoints.MapPost($"{prefix}/invoke", (RequestDelegate)(async ctx =>
        {
            var registry = ctx.RequestServices.GetService<IntelligentUiHostFunctionRegistry>() ?? fallbackRegistry;
            var sessionKey = resolveSession(ctx);
            if (registry.Policy.RequireSession && string.IsNullOrWhiteSpace(sessionKey))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status401Unauthorized,
                    new JsonObject { ["error"] = "An authenticated session is required to invoke host functions." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var body = await ReadJsonObjectBodyAsync(ctx, registry.Policy.MaxRequestBodyBytes).ConfigureAwait(false);
            if (body is null)
            {
                return;
            }

            var functionName = TryReadString(body, "functionName");
            if (string.IsNullOrWhiteSpace(functionName))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status400BadRequest,
                    new JsonObject { ["error"] = "'functionName' is required." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var arguments = body["arguments"] as JsonObject;
            var confirmed = body["confirmed"] is JsonValue cVal && cVal.TryGetValue<bool>(out var b) && b;
            var confirmationToken = TryReadString(body, "confirmationToken");

            if (!registry.TryGet(functionName, out var fn) || fn is null)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject
                    {
                        ["ok"] = false,
                        ["error"] = $"Host function '{functionName}' is not registered.",
                    },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var decision = registry.Policy.Evaluate(fn);
            if (decision.Kind == IntelligentUiHostFunctionDecisionKind.Deny)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status403Forbidden,
                    new JsonObject
                    {
                        ["ok"] = false,
                        ["status"] = "denied",
                        ["error"] = decision.Reason ?? "Host function denied by policy.",
                    },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            if (decision.Kind == IntelligentUiHostFunctionDecisionKind.RequireConfirmation)
            {
                if (!confirmed)
                {
                    var challengeToken = registry.IssueConfirmationToken(fn.Name, arguments, sessionKey);
                    await WriteJsonAsync(
                        ctx.Response,
                        StatusCodes.Status202Accepted,
                        new JsonObject
                        {
                            ["ok"] = false,
                            ["status"] = "confirmation_required",
                            ["functionName"] = fn.Name,
                            ["confirmationToken"] = challengeToken,
                            ["reason"] = decision.Reason ?? "Host function requires explicit user confirmation.",
                        },
                        ctx.RequestAborted).ConfigureAwait(false);
                    return;
                }

                if (!registry.TryConsumeConfirmationToken(
                        confirmationToken,
                        fn.Name,
                        arguments,
                        sessionKey,
                        out var errorCode,
                        out var errorMessage))
                {
                    await WriteJsonAsync(
                        ctx.Response,
                        StatusCodes.Status403Forbidden,
                        new JsonObject
                        {
                            ["ok"] = false,
                            ["status"] = "confirmation_invalid",
                            ["code"] = errorCode,
                            ["error"] = errorMessage,
                        },
                        ctx.RequestAborted).ConfigureAwait(false);
                    return;
                }
            }

            try
            {
                var result = await fn.Handler(arguments, ctx.RequestAborted).ConfigureAwait(false);
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status200OK,
                    new JsonObject
                    {
                        ["ok"] = true,
                        ["result"] = result?.DeepClone(),
                    },
                    ctx.RequestAborted).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested)
            {
                // Request cancelled by client.
            }
            catch (Exception ex)
            {
                ctx.RequestServices.GetService<ILoggerFactory>()
                    ?.CreateLogger("Surfacekraft.IntelligentUi.Hosting.AgUi.Sandbox")
                    .LogError(ex, "Intelligent UI host function '{Function}' failed.", fn.Name);
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status500InternalServerError,
                    new JsonObject
                    {
                        ["ok"] = false,
                        ["error"] = "The host function failed.",
                    },
                    ctx.RequestAborted).ConfigureAwait(false);
            }
        }));

        return endpoints;
    }

    private static string? DefaultSessionKey(HttpContext ctx)
    {
        var user = ctx.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var id = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("sub")?.Value
            ?? user.Identity.Name;
        return string.IsNullOrWhiteSpace(id) ? null : $"user:{id.Trim()}";
    }

    private static string? TryReadString(JsonObject obj, string key) =>
        obj[key] is JsonValue val && val.TryGetValue<string>(out var s) ? s : null;

    private static async Task<JsonObject?> ReadJsonObjectBodyAsync(HttpContext ctx, int maxBytes)
    {
        if (ctx.Request.ContentLength > maxBytes)
        {
            await WriteJsonAsync(
                ctx.Response,
                StatusCodes.Status413PayloadTooLarge,
                new JsonObject { ["error"] = "Request body exceeds maximum size." },
                ctx.RequestAborted).ConfigureAwait(false);
            return null;
        }

        using var ms = new MemoryStream();
        var buffer = new byte[Math.Min(4096, Math.Max(256, maxBytes))];
        var total = 0;
        int read;
        while ((read = await ctx.Request.Body.ReadAsync(buffer, ctx.RequestAborted).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > maxBytes)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status413PayloadTooLarge,
                    new JsonObject { ["error"] = "Request body exceeds maximum size." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return null;
            }

            ms.Write(buffer, 0, read);
        }

        try
        {
            if (JsonNode.Parse(ms.ToArray()) is JsonObject obj)
            {
                return obj;
            }
        }
        catch (JsonException)
        {
            // handled below
        }

        await WriteJsonAsync(
            ctx.Response,
            StatusCodes.Status400BadRequest,
            new JsonObject { ["error"] = "Expected a JSON object request body." },
            ctx.RequestAborted).ConfigureAwait(false);
        return null;
    }

    private static Task WriteJsonAsync(
        HttpResponse response,
        int statusCode,
        JsonObject payload,
        CancellationToken cancellationToken)
    {
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        response.Headers["Cache-Control"] = "no-store";
        return response.WriteAsync(payload.ToJsonString(), cancellationToken);
    }
}
