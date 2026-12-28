using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Surfacekraft.McpApps;

/// <summary>
/// Dependency injection registration helpers for <c>Surfacekraft.McpApps</c>.
/// </summary>
public static class McpAppServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="McpAppHostOptions"/>, <see cref="IMcpAppHostRegistry"/>,
    /// <see cref="IMcpAppConfirmationTokenStore"/>, and <see cref="IMcpAppSessionAccessor"/>
    /// for hosting MCP Apps alongside AG-UI agents.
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
        return services;
    }
}
