using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.Hosting.AGUI;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A2UI.Hosting.CopilotKit;

/// <summary>
/// Options for mapping CopilotKit Runtime v2 companion endpoints (<c>/info</c>, <c>/agent/{agentId}/connect</c>,
/// <c>/agent/{agentId}/stop/{threadId}</c>).
/// </summary>
public sealed class CopilotKitRuntimeOptions
{
    public string RoutePrefix { get; set; } = "/api/copilotkit";
    public string Version { get; set; } = "1.85.0-dotnet";
    public string AgentId { get; set; } = "default";
    public string AgentDescription { get; set; } = "A2UI .NET Agent (Microsoft Agent Framework + A2UI.AgentSdk)";
    public string AgentClassName { get; set; } = nameof(A2uiAguiAgent);
    public bool AudioFileTranscriptionEnabled { get; set; }
}

/// <summary>
/// Endpoint route builder extensions for CopilotKit Runtime v2 companion endpoints
/// (<c>GET /info</c>, <c>POST /agent/{agentId}/connect</c>, <c>POST /agent/{agentId}/stop/{threadId}</c>).
/// </summary>
public static class CopilotKitRuntimeEndpointExtensions
{
    public static IEndpointRouteBuilder MapCopilotKitRuntimeEndpoints(
        this IEndpointRouteBuilder endpoints,
        Action<CopilotKitRuntimeOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var options = new CopilotKitRuntimeOptions();
        configure?.Invoke(options);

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
            };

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

            string? runId = null;
            using (var reader = new StreamReader(ctx.Request.Body))
            {
                var raw = (await reader.ReadToEndAsync(ctx.RequestAborted)).Trim();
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
