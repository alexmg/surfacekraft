using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Surfacekraft.McpApps;

/// <summary>
/// Dependency injection registration helpers for <c>Surfacekraft.McpApps</c>.
/// </summary>
public static class McpAppServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="McpAppHostOptions"/> and a default <see cref="IMcpAppHostRegistry"/>
    /// (<see cref="InMemoryMcpAppHostRegistry"/>) for hosting MCP Apps alongside AG-UI agents.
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

        services.TryAddSingleton(options);
        services.TryAddSingleton<IMcpAppHostRegistry>(new InMemoryMcpAppHostRegistry(options.MaxRegistryEntries));
        return services;
    }
}
