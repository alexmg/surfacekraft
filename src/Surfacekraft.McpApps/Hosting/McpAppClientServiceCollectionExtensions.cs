using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;

namespace Surfacekraft.McpApps;

/// <summary>
/// Dependency injection registration for the turnkey <see cref="McpClientAppHostBackend"/>.
/// </summary>
public static class McpAppClientServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="McpClientAppHostBackend"/> (also as <see cref="IMcpAppHostBackend"/>) and a hosted service that,
    /// at startup, connects one MCP server over the transport returned by <paramref name="transportFactory"/>
    /// (advertising <see cref="McpAppMetadataReader.CreateClientCapabilities"/> automatically) and registers it with the backend.
    /// Call it once per MCP server; read the model-visible tools from <see cref="McpClientAppHostBackend.GetModelTools"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="serverId">The stable server identifier used in bridge requests and tool attribution.</param>
    /// <param name="serverName">The human-readable server name.</param>
    /// <param name="transportFactory">Creates the <see cref="IClientTransport"/> (stdio, HTTP, or in-memory) for this server.</param>
    /// <param name="configure">Optional <see cref="McpAppHostOptions"/> configuration (applied only by the first registration).</param>
    public static IServiceCollection AddMcpAppClient(
        this IServiceCollection services,
        string serverId,
        string serverName,
        Func<IServiceProvider, IClientTransport> transportFactory,
        Action<McpAppHostOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(serverId);
        ArgumentException.ThrowIfNullOrWhiteSpace(serverName);
        ArgumentNullException.ThrowIfNull(transportFactory);

        var options = new McpAppHostOptions();
        configure?.Invoke(options);

        services.TryAddSingleton(options);
        services.TryAddSingleton<IMcpAppHostRegistry>(sp =>
            new InMemoryMcpAppHostRegistry(
                options.MaxRegistryEntries,
                options.RegistryEntryTtl,
                sp.GetService<TimeProvider>()));
        services.TryAddSingleton<IMcpAppResourceCache>(sp =>
            new InMemoryMcpAppResourceCache(
                options.MaxCachedResources,
                options.ResourceCacheTtl,
                sp.GetService<TimeProvider>()));
        services.TryAddSingleton<McpClientAppHostBackend>();
        services.TryAddSingleton<IMcpAppHostBackend>(sp => sp.GetRequiredService<McpClientAppHostBackend>());

        services.AddSingleton<IHostedService>(sp => new McpAppClientRegistrationService(
            serverId,
            serverName,
            transportFactory,
            sp));
        return services;
    }
}
