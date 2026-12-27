using System.Diagnostics;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.AppHost;

internal static class PlaygroundBrowserLaunchExtensions
{
    public static IResourceBuilder<T> WithAutoOpenBrowser<T>(
        this IResourceBuilder<T> builder,
        string endpointName = "http")
        where T : IResourceWithEndpoints
    {
        var opened = 0;

        builder.OnResourceReady((resource, evt, _) =>
        {
            var appBuilder = builder.ApplicationBuilder;
            if (!appBuilder.ExecutionContext.IsRunMode)
            {
                return Task.CompletedTask;
            }

            var endpoint = resource.GetEndpoint(endpointName);
            if (!endpoint.IsAllocated ||
                !Uri.TryCreate(endpoint.Url, UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https"))
            {
                return Task.CompletedTask;
            }

            if (Interlocked.Exchange(ref opened, 1) != 0)
            {
                return Task.CompletedTask;
            }

            var logger = evt.Services
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger(appBuilder.Environment.ApplicationName);
            logger.LogInformation("A2UI Playground is ready at {PlaygroundUrl}", uri);

            if (ShouldOpenBrowser(appBuilder.Configuration))
            {
                logger.LogInformation("Opening A2UI Playground in default browser: {PlaygroundUrl}", uri);
                TryOpenBrowser(uri, logger);
            }

            return Task.CompletedTask;
        });

        return builder;
    }

    private static bool ShouldOpenBrowser(IConfiguration configuration)
    {
        var setting = configuration["PLAYGROUND_OPEN_BROWSER"] ?? Environment.GetEnvironmentVariable("PLAYGROUND_OPEN_BROWSER");
        if (!string.IsNullOrWhiteSpace(setting))
        {
            return setting.Trim().ToLowerInvariant() is "1" or "true" or "yes" or "on";
        }

        if (IsTruthy(Environment.GetEnvironmentVariable("CI")) ||
            IsTruthy(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER")))
        {
            return false;
        }

        if (OperatingSystem.IsLinux() &&
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY")) &&
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            return false;
        }

        return true;
    }

    private static bool IsTruthy(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        value.Trim().ToLowerInvariant() is not ("0" or "false" or "no" or "off");

    private static void TryOpenBrowser(Uri url, ILogger logger)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true });
            }
            else if (OperatingSystem.IsMacOS())
            {
                var psi = new ProcessStartInfo("open") { UseShellExecute = false };
                psi.ArgumentList.Add(url.ToString());
                Process.Start(psi);
            }
            else if (OperatingSystem.IsLinux())
            {
                var psi = new ProcessStartInfo("xdg-open") { UseShellExecute = false };
                psi.ArgumentList.Add(url.ToString());
                Process.Start(psi);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not open A2UI Playground automatically at {PlaygroundUrl}.", url);
        }
    }
}
