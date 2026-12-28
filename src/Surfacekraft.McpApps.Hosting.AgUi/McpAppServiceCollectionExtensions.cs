using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Surfacekraft.McpApps.Hosting.AgUi;

/// <summary>
/// Dependency injection registration helpers for <c>Surfacekraft.McpApps.Hosting.AgUi</c>.
/// </summary>
public static class McpAppServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="McpAppHostOptions"/>, <see cref="IMcpAppHostRegistry"/>,
    /// <see cref="IMcpAppConfirmationTokenStore"/>, and <see cref="IMcpAppSessionAccessor"/>
    /// for hosting MCP Apps alongside ASP.NET Core AG-UI agents.
    /// </summary>
    public static IServiceCollection AddMcpAppsHosting(
        this IServiceCollection services,
        Action<McpAppHostOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = new McpAppHostOptions();
        configure?.Invoke(options);

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.InlineHtmlMaxBytes, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.MaxRequestBodyBytes, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.MaxRegistryEntries, 0);
        if (options.RegistryEntryTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(configure), "RegistryEntryTtl must be positive.");
        }

        if (options.ConfirmationTokenTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(configure), "ConfirmationTokenTtl must be positive.");
        }

        services.AddHttpContextAccessor();
        services.TryAddSingleton(options);
        services.TryAddSingleton<IMcpAppSessionAccessor, HttpContextMcpAppSessionAccessor>();
        services.TryAddSingleton<IMcpAppHostRegistry>(sp =>
            new InMemoryMcpAppHostRegistry(
                options.MaxRegistryEntries,
                options.RegistryEntryTtl,
                sp.GetService<TimeProvider>()));
        services.TryAddSingleton<IMcpAppConfirmationTokenStore>(sp =>
            new InMemoryMcpAppConfirmationTokenStore(
                options.ConfirmationTokenTtl,
                timeProvider: sp.GetService<TimeProvider>()));
        services.TryAddSingleton<IMcpAppResourceCache>(sp =>
            new InMemoryMcpAppResourceCache(
                options.MaxCachedResources,
                options.ResourceCacheTtl,
                sp.GetService<TimeProvider>()));
        services.TryAddSingleton<IMcpAppModelContextStore>(sp =>
            new InMemoryMcpAppModelContextStore(
                options.Policy.MaxModelContextChars,
                options.RegistryEntryTtl,
                sp.GetService<TimeProvider>()));
        return services;
    }

    /// <summary>
    /// Registers the turnkey <see cref="McpClientAppHostBackend"/> as both itself and
    /// <see cref="IMcpAppHostBackend"/>. Connect servers with <c>AddMcpAppClient(...)</c> (<c>Surfacekraft.McpApps</c>)
    /// or call <see cref="McpClientAppHostBackend.RegisterClientAsync"/> with clients you manage yourself.
    /// </summary>
    public static IServiceCollection AddMcpAppClientBackend(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<McpClientAppHostBackend>();
        services.TryAddSingleton<IMcpAppHostBackend>(sp => sp.GetRequiredService<McpClientAppHostBackend>());
        return services;
    }
}
