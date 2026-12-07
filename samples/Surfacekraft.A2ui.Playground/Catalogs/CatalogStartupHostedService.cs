using Surfacekraft.A2ui.Playground.Configuration;

namespace Surfacekraft.A2ui.Playground.Catalogs;

internal sealed class CatalogStartupHostedService(
    IServiceProvider serviceProvider,
    PlaygroundOptions options,
    IHostEnvironment environment,
    ILoggerFactory loggerFactory) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Resolve CatalogService during IHostedService.StartAsync (registered after
        // AddServiceDefaults so OpenTelemetry's TelemetryHostedService listeners are active)
        // rather than in ApplicationStarted, which WebApplicationFactory can outrace and dispose
        // the LoggerFactory before the callback finishes.
        var startupCatalog = serviceProvider.GetRequiredService<CatalogService>();
        var useStaticFrontend = options.ShouldUseStaticFrontend(environment, out var staticRootPath);
        var logger = loggerFactory.CreateLogger(environment.ApplicationName);

        logger.LogInformation(
            "A2UI Playground .NET host ready: catalog={CatalogId} ({ComponentCount} components), model={Model}, frontend={FrontendTarget}",
            startupCatalog.CatalogId,
            startupCatalog.Catalog.Components.Count,
            options.EffectiveModelName,
            useStaticFrontend ? $"static:{staticRootPath}" : options.FrontendUrl);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
