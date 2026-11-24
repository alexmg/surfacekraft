using System.Text.Json;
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

        endpoints.MapGet($"{prefix}/info", () => Results.Json(new
        {
            version = options.Version,
            agents = new Dictionary<string, object>
            {
                [options.AgentId] = new
                {
                    name = options.AgentId,
                    description = options.AgentDescription,
                    className = options.AgentClassName,
                },
            },
            audioFileTranscriptionEnabled = options.AudioFileTranscriptionEnabled,
        }));

        endpoints.MapPost($"{prefix}/agent/{{agentId}}/connect", async (string agentId, HttpContext ctx) =>
        {
            if (!string.Equals(agentId, options.AgentId, StringComparison.Ordinal))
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

        endpoints.MapPost($"{prefix}/agent/{{agentId}}/stop/{{threadId}}", async (
            string agentId,
            string threadId,
            HttpRequest request) =>
        {
            if (!string.Equals(agentId, options.AgentId, StringComparison.Ordinal))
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

        return endpoints;
    }
}
