using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.Hosting.AgUi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Surfacekraft.A2ui.Hosting.CopilotKit;

/// <summary>
/// Endpoint route builder extensions for CopilotKit Runtime v2 companion endpoints
/// (<c>GET /info</c>, <c>POST /agent/{agentId}/connect</c>, <c>POST /agent/{agentId}/stop/{threadId}</c>).
/// </summary>
public static class CopilotKitRuntimeEndpointExtensions
{
    /// <summary>
    /// Maps the CopilotKit Runtime v2 companion HTTP endpoints (<c>GET /info</c>,
    /// <c>POST /agent/{agentId}/connect</c>, and <c>POST /agent/{agentId}/stop/{threadId}</c>).
    /// </summary>
    /// <param name="endpoints">The ASP.NET Core endpoint route builder.</param>
    /// <param name="configure">Optional callback to customize <see cref="CopilotKitRuntimeOptions"/>.</param>
    /// <returns>The <paramref name="endpoints"/> builder for chaining.</returns>
    public static IEndpointRouteBuilder MapCopilotKitRuntimeEndpoints(
        this IEndpointRouteBuilder endpoints,
        Action<CopilotKitRuntimeOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var options = new CopilotKitRuntimeOptions();
        configure?.Invoke(options);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.MaxStopBodyBytes, 0);

        var prefix = options.RoutePrefix.TrimEnd('/');

        endpoints.MapGet($"{prefix}/info", (RequestDelegate)(ctx =>
        {
            var payload = new JsonObject
            {
                ["version"] = options.Version,
                ["agents"] = new JsonObject
                {
                    [options.AgentId] = new JsonObject
                    {
                        ["name"] = options.AgentId,
                        ["description"] = options.AgentDescription,
                        ["className"] = options.AgentClassName,
                    },
                },
                ["audioFileTranscriptionEnabled"] = options.AudioFileTranscriptionEnabled,
                ["a2uiEnabled"] = options.A2uiEnabled,
                ["openGenerativeUIEnabled"] = options.IntelligentUiEnabled,
                ["mcpAppsEnabled"] = options.McpAppsEnabled,
            };

            if (options.A2uiEnabled)
            {
                var a2uiObj = new JsonObject
                {
                    ["enabled"] = true,
                };

                if (options.A2uiAgentIds is { Count: > 0 } agentIds)
                {
                    var agentsArray = new JsonArray();
                    foreach (var id in agentIds)
                    {
                        if (!string.IsNullOrWhiteSpace(id))
                        {
                            agentsArray.Add((JsonNode?)JsonValue.Create(id));
                        }
                    }

                    if (agentsArray.Count > 0)
                    {
                        a2uiObj["agents"] = agentsArray;
                    }
                }

                payload["a2ui"] = a2uiObj;
            }

            if (options.McpAppsEnabled)
            {
                var mcpAppsObj = new JsonObject
                {
                    ["enabled"] = true,
                };

                if (!string.IsNullOrWhiteSpace(options.McpAppsBridgeRoutePrefix))
                {
                    mcpAppsObj["bridgeBaseUrl"] = options.McpAppsBridgeRoutePrefix.Trim().TrimEnd('/');
                }

                payload["mcpApps"] = mcpAppsObj;
            }

            return WriteJsonAsync(ctx.Response, StatusCodes.Status200OK, payload, ctx.RequestAborted);
        }));

        endpoints.MapPost($"{prefix}/agent/{{agentId}}/connect", (RequestDelegate)(async ctx =>
        {
            var agentId = ctx.Request.RouteValues["agentId"]?.ToString() ?? string.Empty;
            if (!string.Equals(agentId, options.AgentId, StringComparison.Ordinal))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject { ["error"] = $"Agent '{agentId}' not found." },
                    ctx.RequestAborted);
                return;
            }

            ctx.Response.Headers.ContentType = "text/event-stream";
            ctx.Response.Headers.CacheControl = "no-cache";
            ctx.Response.Headers.Connection = "keep-alive";
            await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
        }));

        endpoints.MapPost($"{prefix}/agent/{{agentId}}/stop/{{threadId}}", (RequestDelegate)(async ctx =>
        {
            var agentId = ctx.Request.RouteValues["agentId"]?.ToString() ?? string.Empty;
            var threadId = ctx.Request.RouteValues["threadId"]?.ToString() ?? string.Empty;

            if (!string.Equals(agentId, options.AgentId, StringComparison.Ordinal))
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status404NotFound,
                    new JsonObject { ["error"] = $"Agent '{agentId}' not found." },
                    ctx.RequestAborted);
                return;
            }

            if (ctx.Request.ContentLength > options.MaxStopBodyBytes)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status413PayloadTooLarge,
                    new JsonObject { ["error"] = "Stop request body too large." },
                    ctx.RequestAborted);
                return;
            }

            string? runId = null;
            string raw;
            using (var ms = new MemoryStream())
            {
                var buffer = new byte[Math.Min(4096, options.MaxStopBodyBytes)];
                var totalRead = 0;
                int read;
                while ((read = await ctx.Request.Body.ReadAsync(buffer, ctx.RequestAborted)) > 0)
                {
                    totalRead += read;
                    if (totalRead > options.MaxStopBodyBytes)
                    {
                        await WriteJsonAsync(
                            ctx.Response,
                            StatusCodes.Status413PayloadTooLarge,
                            new JsonObject { ["error"] = "Stop request body too large." },
                            ctx.RequestAborted);
                        return;
                    }

                    ms.Write(buffer, 0, read);
                }

                ms.Position = 0;
                using var reader = new StreamReader(ms);
                raw = (await reader.ReadToEndAsync(ctx.RequestAborted)).Trim();
            }

            if (raw.Length > 0)
            {
                try
                {
                    using var doc = JsonDocument.Parse(raw);
                    if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    {
                        await WriteJsonAsync(
                            ctx.Response,
                            StatusCodes.Status400BadRequest,
                            new JsonObject { ["error"] = "Invalid stop request" },
                            ctx.RequestAborted);
                        return;
                    }

                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (!string.Equals(prop.Name, "runId", StringComparison.Ordinal))
                        {
                            await WriteJsonAsync(
                                ctx.Response,
                                StatusCodes.Status400BadRequest,
                                new JsonObject { ["error"] = "Invalid stop request" },
                                ctx.RequestAborted);
                            return;
                        }

                        if (prop.Value.ValueKind != JsonValueKind.String ||
                            string.IsNullOrWhiteSpace(prop.Value.GetString()))
                        {
                            await WriteJsonAsync(
                                ctx.Response,
                                StatusCodes.Status400BadRequest,
                                new JsonObject { ["error"] = "Invalid runId" },
                                ctx.RequestAborted);
                            return;
                        }

                        runId = prop.Value.GetString();
                    }
                }
                catch (JsonException)
                {
                    await WriteJsonAsync(
                        ctx.Response,
                        StatusCodes.Status400BadRequest,
                        new JsonObject { ["error"] = "Invalid stop request" },
                        ctx.RequestAborted);
                    return;
                }
            }

            var registry = ctx.RequestServices.GetRequiredService<ActiveRunRegistry>();
            var stopped = registry.TryStop(threadId, runId);
            if (!stopped)
            {
                await WriteJsonAsync(
                    ctx.Response,
                    StatusCodes.Status200OK,
                    new JsonObject { ["stopped"] = false },
                    ctx.RequestAborted);
                return;
            }

            await WriteJsonAsync(
                ctx.Response,
                StatusCodes.Status200OK,
                new JsonObject
                {
                    ["stopped"] = true,
                    ["interrupt"] = new JsonObject
                    {
                        ["type"] = "RUN_ERROR",
                        ["message"] = "Run stopped by user",
                        ["code"] = "STOPPED",
                    },
                },
                ctx.RequestAborted);
        }));

        return endpoints;
    }

    private static Task WriteJsonAsync(
        HttpResponse response,
        int statusCode,
        JsonObject payload,
        CancellationToken cancellationToken)
    {
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        return response.WriteAsync(payload.ToJsonString(), cancellationToken);
    }
}
