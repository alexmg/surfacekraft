using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;

namespace Surfacekraft.McpApps;

/// <summary>
/// Hosted service that connects one MCP server at startup and registers it with <see cref="McpClientAppHostBackend"/>.
/// </summary>
internal sealed class McpAppClientRegistrationService(
    string serverId,
    string serverName,
    Func<IServiceProvider, IClientTransport> transportFactory,
    IServiceProvider services) : IHostedService, IAsyncDisposable
{
    private McpClient? _client;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var backend = services.GetRequiredService<McpClientAppHostBackend>();
        var loggerFactory = services.GetService<ILoggerFactory>();

        var clientOptions = new McpClientOptions
        {
            Capabilities = McpAppMetadataReader.CreateClientCapabilities(),
        };

        _client = await McpClient
            .CreateAsync(transportFactory(services), clientOptions, loggerFactory, cancellationToken)
            .ConfigureAwait(false);
        await backend.RegisterClientAsync(serverId, serverName, _client, cancellationToken).ConfigureAwait(false);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await DisposeAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        var client = Interlocked.Exchange(ref _client, null);
        if (client is not null)
        {
            services.GetService<McpClientAppHostBackend>()?.UnregisterClient(serverId);
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }
}
