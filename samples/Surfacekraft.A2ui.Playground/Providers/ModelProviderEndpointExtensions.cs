using System.Text.Json;
using Surfacekraft.A2ui.Playground.Configuration;

namespace Surfacekraft.A2ui.Playground.Providers;

/// <summary>
/// Minimal API endpoints under <c>/api/models</c> and <c>/api/providers</c> powering the
/// Playground's model picker and runtime Model Providers management drawer.
/// </summary>
public static class ModelProviderEndpointExtensions
{
    public static WebApplication MapModelProviderEndpoints(this WebApplication app)
    {
        app.MapGet("/api/models", (IModelProviderRegistry registry, HttpResponse response) =>
        {
            response.Headers.CacheControl = "no-store";
            var catalog = registry.GetModelsSnapshot();
            return Results.Json(new
            {
                defaultModel = catalog.DefaultModel,
                models = catalog.Models.Select(m => new
                {
                    id = m.Id,
                    label = m.Label,
                    note = m.Note,
                    available = m.Available,
                    reason = m.Reason,
                    providerId = m.ProviderId,
                    model = m.Model,
                    apiMode = m.ApiMode is { } mode ? FormatApiMode(mode) : null,
                    origin = m.Origin is { } origin ? FormatOrigin(origin) : null,
                    isDefault = m.IsDefault,
                }),
            });
        });

        app.MapGet("/api/providers", (IModelProviderRegistry registry, HttpResponse response) =>
        {
            response.Headers.CacheControl = "no-store";
            return Results.Json(SerializeRegistry(registry.GetRegistrySnapshot()));
        });

        app.MapPost("/api/providers", async (
            HttpContext httpContext,
            IModelProviderRegistry registry) =>
        {
            ModelProviderUpsertRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<ModelProviderUpsertRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for model provider." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            try
            {
                var created = await registry.AddProviderAsync(req, httpContext.RequestAborted);
                return Results.Json(
                    new { ok = true, provider = SerializeProvider(created), registry = SerializeRegistry(registry.GetRegistrySnapshot()) },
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

        app.MapPut("/api/providers/{id}", async (
            string id,
            HttpContext httpContext,
            IModelProviderRegistry registry) =>
        {
            ModelProviderUpsertRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<ModelProviderUpsertRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for model provider update." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            try
            {
                var updated = await registry.UpdateProviderAsync(id, req, httpContext.RequestAborted);
                return Results.Json(new { ok = true, provider = SerializeProvider(updated), registry = SerializeRegistry(registry.GetRegistrySnapshot()) });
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

        app.MapPatch("/api/providers/{id}", async (
            string id,
            HttpContext httpContext,
            IModelProviderRegistry registry) =>
        {
            ModelProviderPatchRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<ModelProviderPatchRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for model provider patch." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            try
            {
                var updated = await registry.PatchProviderAsync(id, req, httpContext.RequestAborted);
                return Results.Json(new { ok = true, provider = SerializeProvider(updated), registry = SerializeRegistry(registry.GetRegistrySnapshot()) });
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

        app.MapDelete("/api/providers/{id}", async (
            string id,
            IModelProviderRegistry registry,
            CancellationToken ct) =>
        {
            try
            {
                var deleted = await registry.DeleteProviderAsync(id, ct);
                if (!deleted)
                {
                    return Results.NotFound(new { ok = false, error = $"Model provider '{id}' was not found." });
                }

                return Results.Json(new { ok = true, registry = SerializeRegistry(registry.GetRegistrySnapshot()) });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { ok = false, error = ex.Message });
            }
        });

        app.MapPost("/api/providers/{id}/default", async (
            string id,
            IModelProviderRegistry registry,
            CancellationToken ct) =>
        {
            try
            {
                var updated = await registry.SetDefaultProviderAsync(id, ct);
                return Results.Json(new { ok = true, provider = SerializeProvider(updated), registry = SerializeRegistry(registry.GetRegistrySnapshot()) });
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(new { ok = false, error = ex.Message });
            }
        });

        app.MapPost("/api/providers/test", async (
            HttpContext httpContext,
            IModelProviderRegistry registry) =>
        {
            ModelProviderUpsertRequest? req;
            try
            {
                req = await httpContext.Request.ReadFromJsonAsync<ModelProviderUpsertRequest>(httpContext.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Invalid JSON payload for model provider test." });
            }

            if (req is null)
            {
                return Results.BadRequest(new { error = "Request body is required." });
            }

            var result = await registry.TestConnectionAsync(req, existingProviderId: null, httpContext.RequestAborted);
            return Results.Json(SerializeTestResult(result));
        });

        app.MapPost("/api/providers/{id}/test", async (
            string id,
            HttpContext httpContext,
            IModelProviderRegistry registry) =>
        {
            ModelProviderUpsertRequest? req = null;
            if (httpContext.Request.ContentLength is > 0)
            {
                try
                {
                    req = await httpContext.Request.ReadFromJsonAsync<ModelProviderUpsertRequest>(httpContext.RequestAborted);
                }
                catch (JsonException)
                {
                    return Results.BadRequest(new { error = "Invalid JSON payload for model provider test." });
                }
            }

            try
            {
                var result = await registry.TestConnectionAsync(req ?? new ModelProviderUpsertRequest(), existingProviderId: id, httpContext.RequestAborted);
                return Results.Json(SerializeTestResult(result));
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(new { ok = false, error = ex.Message });
            }
        });

        return app;
    }

    private static object SerializeRegistry(ModelProviderRegistrySnapshot snapshot) => new
    {
        configPath = snapshot.ConfigPath,
        defaultProviderId = snapshot.DefaultProviderId,
        providers = snapshot.Providers.Select(SerializeProvider),
    };

    private static object SerializeProvider(ModelProviderSnapshot provider) => new
    {
        id = provider.Id,
        label = provider.Label,
        origin = FormatOrigin(provider.Origin),
        endpoint = provider.Endpoint,
        endpointDisplay = provider.EndpointDisplay,
        model = provider.Model,
        apiKey = provider.ApiKey,
        hasApiKey = provider.HasApiKey,
        apiMode = FormatApiMode(provider.ApiMode),
        note = provider.Note,
        enabled = provider.Enabled,
        isDefault = provider.IsDefault,
        available = provider.Available,
        unavailableReason = provider.UnavailableReason,
    };

    private static object SerializeTestResult(ModelProviderTestResult result) => new
    {
        ok = result.Ok,
        error = result.Error,
        durationMs = result.DurationMs,
        model = result.Model,
        apiMode = FormatApiMode(result.ApiMode),
        endpointDisplay = result.EndpointDisplay,
        replyPreview = result.ReplyPreview,
    };

    private static string FormatOrigin(ModelProviderOrigin origin) => origin switch
    {
        ModelProviderOrigin.Env => "env",
        ModelProviderOrigin.Seeded => "seeded",
        _ => "user",
    };

    private static string FormatApiMode(OpenAiApiMode mode) => mode switch
    {
        OpenAiApiMode.Responses => "responses",
        _ => "chat",
    };
}
