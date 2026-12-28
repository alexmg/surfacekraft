using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.McpApps.Hosting.AgUi;

/// <summary>
/// ASP.NET Core endpoint route builder extensions for mediated MCP Apps host endpoints:
/// <c>GET {prefix}/resource</c>, <c>POST {prefix}/tools/call</c>, and <c>POST {prefix}/resources/read</c>.
/// </summary>
public static class McpAppEndpointExtensions
{
    /// <summary>
    /// Maps the mediated MCP Apps host endpoints backed by <see cref="IMcpAppHostRegistry"/>,
    /// <see cref="IMcpAppHostBackend"/>, <see cref="IMcpAppConfirmationTokenStore"/>, and <see cref="McpAppHostOptions"/>.
    /// </summary>
    public static IEndpointRouteBuilder MapMcpAppHostEndpoints(
        this IEndpointRouteBuilder endpoints,
        string? routePrefix = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var options = endpoints.ServiceProvider.GetService<McpAppHostOptions>() ?? new McpAppHostOptions();
        var prefix = (string.IsNullOrWhiteSpace(routePrefix) ? options.RoutePrefix : routePrefix).TrimEnd('/');
        var fallbackTokenStore = new InMemoryMcpAppConfirmationTokenStore(options.ConfirmationTokenTtl);

        if (!options.RequireSessionBinding)
        {
            endpoints.ServiceProvider.GetService<ILoggerFactory>()
                ?.CreateLogger("Surfacekraft.McpApps.Hosting.AgUi.Bridge")
                .LogWarning(
                    "MCP Apps host endpoints are mapped with McpAppHostOptions.RequireSessionBinding = false: " +
                    "requests without an authenticated session share one unbound scope. Enable RequireSessionBinding on any host exposed beyond localhost.");
        }

        endpoints.MapGet($"{prefix}/resource", (RequestDelegate)(async ctx =>
        {
            var appId = ctx.Request.Query["appId"].FirstOrDefault();
            var registry = ctx.RequestServices.GetRequiredService<IMcpAppHostRegistry>();
            var sessionKey = ctx.RequestServices.GetService<IMcpAppSessionAccessor>()?.GetCurrentSessionKey();
            if (options.RequireSessionBinding && string.IsNullOrWhiteSpace(sessionKey))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status401Unauthorized,
                    new JsonObject { ["error"] = "An authenticated session is required for MCP App host requests." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            if (string.IsNullOrWhiteSpace(appId))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject { ["error"] = "MCP App resource not found." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            if (!registry.TryGetForSession(appId, sessionKey, out var record, out _) ||
                record is null)
            {
                // A session mismatch is deliberately indistinguishable from an unknown appId (no existence oracle).
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject { ["error"] = "MCP App resource not found." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            ctx.Response.StatusCode = StatusCodes.Status200OK;
            ctx.Response.ContentType = "text/html; charset=utf-8";
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["Cache-Control"] = "no-store";
            ctx.Response.Headers["Content-Security-Policy"] = record.Resource.Csp.Policy;
            await ctx.Response.WriteAsync(record.Resource.Html, ctx.RequestAborted).ConfigureAwait(false);
        }));

        endpoints.MapPost($"{prefix}/tools/call", (RequestDelegate)(async ctx =>
        {
            var body = await ReadJsonObjectBodyAsync(ctx, options.MaxRequestBodyBytes).ConfigureAwait(false);
            if (body is null)
            {
                return;
            }

            var appId = TryReadString(body, "appId");
            var toolName = TryReadString(body, "toolName");
            var requestedServerId = TryReadString(body, "serverId");
            var confirmed = body["confirmed"] is JsonValue cVal && cVal.TryGetValue<bool>(out var b) && b;
            var confirmationToken = TryReadString(body, "confirmationToken");
            var arguments = body["arguments"] as JsonObject;

            if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(toolName))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status400BadRequest,
                    new JsonObject { ["error"] = "Both 'appId' and 'toolName' are required." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var registry = ctx.RequestServices.GetRequiredService<IMcpAppHostRegistry>();
            var sessionKey = ctx.RequestServices.GetService<IMcpAppSessionAccessor>()?.GetCurrentSessionKey();
            if (options.RequireSessionBinding && string.IsNullOrWhiteSpace(sessionKey))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status401Unauthorized,
                    new JsonObject { ["error"] = "An authenticated session is required for MCP App host requests." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }
            if (!registry.TryGetForSession(appId, sessionKey, out var record, out _) || record is null)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject { ["error"] = $"Unknown MCP App invocation '{appId}'." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var targetServerId = string.IsNullOrWhiteSpace(requestedServerId)
                ? record.ServerId
                : requestedServerId.Trim();

            var backend = ctx.RequestServices.GetRequiredService<IMcpAppHostBackend>();
            var descriptor = await backend.FindToolAsync(targetServerId, toolName.Trim(), ctx.RequestAborted).ConfigureAwait(false);
            if (descriptor is null)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject { ["error"] = $"Tool '{toolName}' was not found on server '{targetServerId}'." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            using var bridgeActivity = McpAppDiagnostics.ActivitySource.StartActivity("mcp_apps.bridge.tools_call");
            bridgeActivity?.SetTag("mcp_apps.server", targetServerId);
            bridgeActivity?.SetTag("mcp_apps.tool", descriptor.ToolName);
            var observers = SafeBridgeObserver.WrapAll(
                ctx.RequestServices.GetServices<IMcpAppBridgeObserver>(),
                ctx.RequestServices.GetService<ILoggerFactory>());

            var initialDecision = options.Policy.EvaluateToolCall(new McpAppToolCallRequestContext(
                OwningServerId: record.ServerId,
                TargetServerId: targetServerId,
                ToolName: descriptor.ToolName,
                ReadOnlyHint: descriptor.ReadOnlyHint,
                DestructiveHint: descriptor.DestructiveHint,
                IsVisibleToApp: descriptor.IsVisibleToApp,
                UserConfirmed: false));

            if (initialDecision.Kind == McpAppBridgeDecisionKind.Deny)
            {
                McpAppDiagnostics.RecordBridgeRequest(McpAppConstants.MethodToolsCall, "deny", targetServerId, descriptor.ToolName);
                foreach (var obs in observers) obs.OnBridgeDecision(record.AppId, McpAppConstants.MethodToolsCall, targetServerId, descriptor.ToolName, "deny", initialDecision.Reason);
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status403Forbidden,
                    new JsonObject
                    {
                        ["ok"] = false,
                        ["status"] = "denied",
                        ["error"] = initialDecision.Reason ?? "Tool call denied by host policy.",
                    },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            if (initialDecision.Kind == McpAppBridgeDecisionKind.RequireConfirmation)
            {
                var tokenStore = ctx.RequestServices.GetService<IMcpAppConfirmationTokenStore>() ?? fallbackTokenStore;
                var argsHash = McpAppArgumentsCanonicalizer.ComputeHash(arguments);

                if (!confirmed)
                {
                    McpAppDiagnostics.RecordBridgeRequest(McpAppConstants.MethodToolsCall, "confirm", targetServerId, descriptor.ToolName);
                    foreach (var obs in observers) obs.OnBridgeDecision(record.AppId, McpAppConstants.MethodToolsCall, targetServerId, descriptor.ToolName, "confirm", initialDecision.Reason);
                    var challengeToken = tokenStore.Issue(
                        record.AppId,
                        sessionKey,
                        targetServerId,
                        descriptor.ToolName,
                        argsHash);

                    await WriteJsonAsync(
                        ctx.Response,
                        StatusCodes.Status202Accepted,
                        new JsonObject
                        {
                            ["ok"] = false,
                            ["status"] = "confirmation_required",
                            ["appId"] = record.AppId,
                            ["serverId"] = targetServerId,
                            ["serverName"] = descriptor.ServerName,
                            ["toolName"] = descriptor.ToolName,
                            ["confirmationToken"] = challengeToken,
                            ["reason"] = initialDecision.Reason ?? "Tool requires explicit user confirmation.",
                        },
                        ctx.RequestAborted).ConfigureAwait(false);
                    return;
                }

                var validation = tokenStore.TryConsume(
                    confirmationToken,
                    record.AppId,
                    sessionKey,
                    targetServerId,
                    descriptor.ToolName,
                    argsHash);

                if (!validation.IsValid)
                {
                    McpAppDiagnostics.RecordBridgeRequest(McpAppConstants.MethodToolsCall, "deny", targetServerId, descriptor.ToolName);
                    foreach (var obs in observers) obs.OnBridgeDecision(record.AppId, McpAppConstants.MethodToolsCall, targetServerId, descriptor.ToolName, "deny", validation.ErrorMessage);
                    await WriteJsonAsync(
                        ctx.Response,
                        StatusCodes.Status403Forbidden,
                        new JsonObject
                        {
                            ["ok"] = false,
                            ["status"] = "confirmation_invalid",
                            ["code"] = validation.Code,
                            ["error"] = validation.ErrorMessage ?? "Invalid or expired confirmation token.",
                        },
                        ctx.RequestAborted).ConfigureAwait(false);
                    return;
                }
            }

            McpAppDiagnostics.RecordBridgeRequest(McpAppConstants.MethodToolsCall, "allow", targetServerId, descriptor.ToolName);
            foreach (var obs in observers) obs.OnBridgeDecision(record.AppId, McpAppConstants.MethodToolsCall, targetServerId, descriptor.ToolName, "allow");

            var execStopwatch = Stopwatch.StartNew();
            var execResult = await backend.CallToolAsync(targetServerId, descriptor.ToolName, arguments, ctx.RequestAborted)
                .ConfigureAwait(false);
            execStopwatch.Stop();
            bridgeActivity?.SetTag("mcp_apps.is_error", execResult.IsError);

            // Intentional early dispose (on top of `using`): the span must end before the response is flushed.
            bridgeActivity?.Dispose();
            foreach (var obs in observers) obs.OnToolCallExecuted(record.AppId, targetServerId, descriptor.ToolName, execResult.IsError, execStopwatch.Elapsed);

            var responseObj = new JsonObject
            {
                ["ok"] = !execResult.IsError,
                ["isError"] = execResult.IsError,
                ["result"] = execResult.Content?.DeepClone() ?? new JsonObject(),
            };
            if (!string.IsNullOrWhiteSpace(execResult.ErrorMessage))
            {
                ctx.RequestServices.GetService<ILoggerFactory>()
                    ?.CreateLogger("Surfacekraft.McpApps.Hosting.AgUi.Bridge")
                    .LogWarning(
                        "MCP App tools/call '{Tool}' on server '{Server}' failed: {Error}",
                        descriptor.ToolName,
                        targetServerId,
                        execResult.ErrorMessage);
                responseObj["error"] = options.IncludeToolErrorDetails
                    ? execResult.ErrorMessage
                    : "The tool call failed.";
            }

            await WriteJsonAsync(ctx.Response, StatusCodes.Status200OK, responseObj, ctx.RequestAborted)
                .ConfigureAwait(false);
        }));

        endpoints.MapPost($"{prefix}/resources/read", (RequestDelegate)(async ctx =>
        {
            var body = await ReadJsonObjectBodyAsync(ctx, options.MaxRequestBodyBytes).ConfigureAwait(false);
            if (body is null)
            {
                return;
            }

            var appId = TryReadString(body, "appId");
            var uri = TryReadString(body, "uri");
            var requestedServerId = TryReadString(body, "serverId");

            if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(uri))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status400BadRequest,
                    new JsonObject { ["error"] = "Both 'appId' and 'uri' are required." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var registry = ctx.RequestServices.GetRequiredService<IMcpAppHostRegistry>();
            var sessionKey = ctx.RequestServices.GetService<IMcpAppSessionAccessor>()?.GetCurrentSessionKey();
            if (options.RequireSessionBinding && string.IsNullOrWhiteSpace(sessionKey))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status401Unauthorized,
                    new JsonObject { ["error"] = "An authenticated session is required for MCP App host requests." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }
            if (!registry.TryGetForSession(appId, sessionKey, out var record, out _) || record is null)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject { ["error"] = $"Unknown MCP App invocation '{appId}'." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var targetServerId = string.IsNullOrWhiteSpace(requestedServerId)
                ? record.ServerId
                : requestedServerId.Trim();

            using var readActivity = McpAppDiagnostics.ActivitySource.StartActivity("mcp_apps.bridge.resources_read");
            readActivity?.SetTag("mcp_apps.server", targetServerId);
            readActivity?.SetTag("mcp_apps.resource_uri", uri.Trim());
            var observers = SafeBridgeObserver.WrapAll(
                ctx.RequestServices.GetServices<IMcpAppBridgeObserver>(),
                ctx.RequestServices.GetService<ILoggerFactory>());

            var decision = options.Policy.EvaluateResourceRead(record.ServerId, targetServerId, uri);
            if (decision.Kind != McpAppBridgeDecisionKind.Allow)
            {
                McpAppDiagnostics.RecordBridgeRequest(McpAppConstants.MethodResourcesRead, "deny", targetServerId);
                foreach (var obs in observers) obs.OnBridgeDecision(record.AppId, McpAppConstants.MethodResourcesRead, targetServerId, uri, "deny", decision.Reason);
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status403Forbidden,
                    new JsonObject
                    {
                        ["ok"] = false,
                        ["status"] = "denied",
                        ["error"] = decision.Reason ?? "Resource read denied by host policy.",
                    },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            McpAppDiagnostics.RecordBridgeRequest(McpAppConstants.MethodResourcesRead, "allow", targetServerId);
            foreach (var obs in observers) obs.OnBridgeDecision(record.AppId, McpAppConstants.MethodResourcesRead, targetServerId, uri, "allow");

            var backend = ctx.RequestServices.GetRequiredService<IMcpAppHostBackend>();
            var resource = await backend.ReadRawResourceAsync(targetServerId, uri.Trim(), ctx.RequestAborted)
                .ConfigureAwait(false);
            readActivity?.Dispose();

            if (resource is null)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject { ["error"] = $"Resource '{uri}' was not found on server '{targetServerId}'." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var entryObj = new JsonObject
            {
                ["uri"] = resource.Uri,
            };
            if (!string.IsNullOrWhiteSpace(resource.MimeType))
            {
                entryObj["mimeType"] = resource.MimeType;
            }

            if (resource.IsBlob)
            {
                entryObj["blob"] = resource.BlobBase64;
            }
            else
            {
                entryObj["text"] = resource.Text ?? string.Empty;
            }

            await WriteJsonAsync(
                ctx.Response,
                StatusCodes.Status200OK,
                new JsonObject
                {
                    ["ok"] = true,
                    ["contents"] = new JsonArray { (JsonNode)entryObj },
                },
                ctx.RequestAborted).ConfigureAwait(false);
        }));

        endpoints.MapPost($"{prefix}/context", (RequestDelegate)(async ctx =>
        {
            var body = await ReadJsonObjectBodyAsync(ctx, options.MaxRequestBodyBytes).ConfigureAwait(false);
            if (body is null)
            {
                return;
            }

            var appId = TryReadString(body, "appId");
            var threadId = TryReadString(body, "threadId");
            var text = TryReadString(body, "text");

            if (string.IsNullOrWhiteSpace(appId))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status400BadRequest,
                    new JsonObject { ["error"] = "'appId' is required." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var registry = ctx.RequestServices.GetRequiredService<IMcpAppHostRegistry>();
            var sessionKey = ctx.RequestServices.GetService<IMcpAppSessionAccessor>()?.GetCurrentSessionKey();
            if (options.RequireSessionBinding && string.IsNullOrWhiteSpace(sessionKey))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status401Unauthorized,
                    new JsonObject { ["error"] = "An authenticated session is required for MCP App host requests." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }
            if (!registry.TryGetForSession(appId, sessionKey, out var record, out _) || record is null)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject { ["error"] = $"Unknown MCP App invocation '{appId}'." },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var observers = SafeBridgeObserver.WrapAll(
                ctx.RequestServices.GetServices<IMcpAppBridgeObserver>(),
                ctx.RequestServices.GetService<ILoggerFactory>());
            if (!options.Policy.AllowModelContextUpdates)
            {
                McpAppDiagnostics.RecordBridgeRequest(McpAppConstants.MethodUpdateModelContext, "deny", record.ServerId, record.ToolName);
                foreach (var obs in observers) obs.OnBridgeDecision(record.AppId, McpAppConstants.MethodUpdateModelContext, record.ServerId, record.ToolName, "deny", "Model context updates are disabled by host policy.");
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status403Forbidden,
                    new JsonObject
                    {
                        ["ok"] = false,
                        ["status"] = "denied",
                        ["error"] = "Guest model context updates are disabled by host policy.",
                    },
                    ctx.RequestAborted).ConfigureAwait(false);
                return;
            }

            var contextStore = ctx.RequestServices.GetService<IMcpAppModelContextStore>();
            if (contextStore is not null)
            {
                var scopeKey = McpAppAguiBridgeAgent.ResolveModelContextScopeKey(sessionKey, threadId);
                contextStore.Upsert(
                    scopeKey,
                    new McpAppModelContextEntry(
                        record.AppId,
                        record.ServerId,
                        record.ToolName,
                        text ?? string.Empty,
                        DateTimeOffset.UtcNow));
            }

            McpAppDiagnostics.RecordBridgeRequest(McpAppConstants.MethodUpdateModelContext, "allow", record.ServerId, record.ToolName);
            foreach (var obs in observers) obs.OnBridgeDecision(record.AppId, McpAppConstants.MethodUpdateModelContext, record.ServerId, record.ToolName, "allow");

            await WriteJsonAsync(
                ctx.Response,
                StatusCodes.Status200OK,
                new JsonObject { ["ok"] = true },
                ctx.RequestAborted).ConfigureAwait(false);
        }));

        return endpoints;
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
        var buffer = new byte[Math.Min(4096, maxBytes)];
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
