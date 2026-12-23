using System.Text.Json;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Minimal API endpoints under <c>/api/mcp/servers</c> powering the Playground's MCP server drawer.
/// </summary>
public static class McpEndpointExtensions
{
    public static WebApplication MapMcpServerEndpoints(this WebApplication app)
    {
        app.MapGet("/api/mcp/servers", (IMcpServerRegistry registry, HttpResponse response) =>
        {
            response.Headers.CacheControl = "no-store";
            return Results.Json(SerializeRegistry(registry.GetSnapshot()));
        });

        app.MapPost("/api/mcp/servers", async (
            HttpContext httpContext,
            IMcpServerRegistry registry) =>
        {
            McpServerUpsertRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<McpServerUpsertRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for MCP server." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            try
            {
                var created = await registry.AddServerAsync(req, httpContext.RequestAborted);
                return Results.Json(
                    new { ok = true, server = SerializeServer(created), registry = SerializeRegistry(registry.GetSnapshot()) },
                    statusCode: StatusCodes.Status201Created);
            }
            catch (InvalidOperationException ex)
            {
                var status = ex.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase)
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status400BadRequest;
                return Results.Json(new { ok = false, error = ex.Message }, statusCode: status);
            }
        });

        app.MapPut("/api/mcp/servers/{id}", async (
            string id,
            HttpContext httpContext,
            IMcpServerRegistry registry) =>
        {
            McpServerUpsertRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<McpServerUpsertRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for MCP server update." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            try
            {
                var updated = await registry.UpdateServerAsync(id, req, httpContext.RequestAborted);
                return Results.Json(new { ok = true, server = SerializeServer(updated), registry = SerializeRegistry(registry.GetSnapshot()) });
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(new { ok = false, error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { ok = false, error = ex.Message });
            }
        });

        app.MapPatch("/api/mcp/servers/{id}", async (
            string id,
            HttpContext httpContext,
            IMcpServerRegistry registry) =>
        {
            McpServerPatchRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<McpServerPatchRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for MCP server patch." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            try
            {
                var updated = await registry.PatchServerAsync(id, req, httpContext.RequestAborted);
                return Results.Json(new { ok = true, server = SerializeServer(updated), registry = SerializeRegistry(registry.GetSnapshot()) });
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(new { ok = false, error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { ok = false, error = ex.Message });
            }
        });

        app.MapDelete("/api/mcp/servers/{id}", async (
            string id,
            IMcpServerRegistry registry,
            CancellationToken ct) =>
        {
            try
            {
                var deleted = await registry.DeleteServerAsync(id, ct);
                if (!deleted)
                {
                    return Results.NotFound(new { ok = false, error = $"MCP server '{id}' was not found." });
                }

                return Results.Json(new { ok = true, registry = SerializeRegistry(registry.GetSnapshot()) });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { ok = false, error = ex.Message });
            }
        });

        app.MapPost("/api/mcp/servers/{id}/reconnect", async (
            string id,
            IMcpServerRegistry registry,
            CancellationToken ct) =>
        {
            try
            {
                var server = await registry.ReconnectServerAsync(id, ct);
                return Results.Json(new { ok = true, server = SerializeServer(server), registry = SerializeRegistry(registry.GetSnapshot()) });
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(new { ok = false, error = ex.Message });
            }
        });

        app.MapPost("/api/mcp/servers/test", async (
            HttpContext httpContext,
            IMcpServerRegistry registry) =>
        {
            McpServerUpsertRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<McpServerUpsertRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for MCP test connection." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            var result = await registry.TestConnectionAsync(req, existingServerId: null, httpContext.RequestAborted);
            return Results.Json(SerializeTestResult(result));
        });

        app.MapPost("/api/mcp/servers/{id}/test", async (
            string id,
            HttpContext httpContext,
            IMcpServerRegistry registry) =>
        {
            McpServerUpsertRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<McpServerUpsertRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for MCP test connection." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            var result = await registry.TestConnectionAsync(req, existingServerId: id, httpContext.RequestAborted);
            return Results.Json(SerializeTestResult(result));
        });

        app.MapPost("/api/mcp/servers/import", async (
            HttpContext httpContext,
            IMcpServerRegistry registry) =>
        {
            McpImportJsonRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<McpImportJsonRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for MCP import." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            var result = await registry.ImportJsonAsync(req, httpContext.RequestAborted);
            return Results.Json(new
            {
                ok = result.Ok,
                previewOnly = result.PreviewOnly,
                importedCount = result.ImportedCount,
                overwrittenCount = result.OverwrittenCount,
                skippedCount = result.SkippedCount,
                error = result.Error,
                warnings = result.Warnings,
                items = result.Items.Select(i => new
                {
                    id = i.Id,
                    name = i.Name,
                    transport = FormatTransport(i.Transport),
                    httpMode = FormatHttpMode(i.HttpMode),
                    summary = i.Summary,
                    exists = i.Exists,
                    existingOrigin = i.ExistingOrigin is { } origin ? FormatOrigin(origin) : null,
                    action = i.Action,
                }),
                registry = result.Ok && !result.PreviewOnly
                    ? SerializeRegistry(registry.GetSnapshot())
                    : null,
            });
        });

        return app;
    }

    private static object SerializeRegistry(McpRegistrySnapshot snapshot) => new
    {
        allowStdio = snapshot.AllowStdio,
        connectTimeoutSeconds = snapshot.ConnectTimeoutSeconds,
        toolTimeoutSeconds = snapshot.ToolTimeoutSeconds,
        configPath = snapshot.ConfigPath,
        servers = snapshot.Servers.Select(SerializeServer),
    };

    private static object SerializeServer(McpServerSnapshot server) => new
    {
        id = server.Id,
        name = server.Name,
        origin = FormatOrigin(server.Origin),
        transport = FormatTransport(server.Transport),
        httpMode = FormatHttpMode(server.HttpMode),
        enabled = server.Enabled,
        catalogScope = FormatCatalogScope(server.CatalogScope),
        status = FormatStatus(server.Status),
        statusMessage = server.StatusMessage,
        command = server.Command,
        args = server.Args,
        workingDirectory = server.WorkingDirectory,
        env = server.Env.Select(e => new { key = e.Key, value = e.Value, isSecret = e.IsSecret, hasValue = e.HasValue }),
        url = server.Url,
        headers = server.Headers.Select(h => new { key = h.Key, value = h.Value, isSecret = h.IsSecret, hasValue = h.HasValue }),
        instructions = server.Instructions,
        tools = server.Tools.Select(SerializeTool),
        enabledToolCount = server.EnabledToolCount,
        totalToolCount = server.TotalToolCount,
        lastConnectedAt = server.LastConnectedAt,
        workspaceSummary = server.WorkspaceSummary,
    };

    private static object SerializeTool(McpToolInfo tool) => new
    {
        name = tool.Name,
        exposedName = tool.ExposedName,
        title = tool.Title,
        description = tool.Description,
        enabled = tool.Enabled,
        readOnlyHint = tool.ReadOnlyHint,
        destructiveHint = tool.DestructiveHint,
        idempotentHint = tool.IdempotentHint,
        openWorldHint = tool.OpenWorldHint,
        isDryRunPreview = tool.IsDryRunPreview,
        uiResourceUri = tool.UiResourceUri,
    };

    private static object SerializeTestResult(McpTestConnectionResult result) => new
    {
        ok = result.Ok,
        error = result.Error,
        durationMs = result.DurationMs,
        tools = result.Tools.Select(SerializeTool),
        warnings = result.Warnings,
    };

    private static string FormatOrigin(McpServerOrigin origin) => origin switch
    {
        McpServerOrigin.BuiltIn => "builtIn",
        McpServerOrigin.Seeded => "seeded",
        _ => "user",
    };

    private static string FormatTransport(McpTransportKind kind) => kind switch
    {
        McpTransportKind.Http => "http",
        _ => "stdio",
    };

    private static string FormatHttpMode(McpHttpMode mode) => mode switch
    {
        McpHttpMode.StreamableHttp => "streamableHttp",
        McpHttpMode.Sse => "sse",
        _ => "auto",
    };

    private static string FormatCatalogScope(McpCatalogScope scope) => scope switch
    {
        McpCatalogScope.Playground => "playground",
        McpCatalogScope.CodeAnalyzer => "code-analyzer",
        _ => "all",
    };

    private static string FormatStatus(McpServerConnectionStatus status) => status switch
    {
        McpServerConnectionStatus.Ready => "ready",
        McpServerConnectionStatus.Connecting => "connecting",
        McpServerConnectionStatus.Error => "error",
        McpServerConnectionStatus.Disconnected => "disconnected",
        _ => "disabled",
    };
}
