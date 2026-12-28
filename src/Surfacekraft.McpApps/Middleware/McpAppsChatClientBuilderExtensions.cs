using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Surfacekraft.Abstractions;

namespace Surfacekraft.McpApps;

/// <summary>
/// <see cref="ChatClientBuilder"/> extensions for registering <see cref="McpAppsChatClient"/> middleware.
/// </summary>
public static class McpAppsChatClientBuilderExtensions
{
    /// <summary>
    /// Adds <see cref="McpAppsChatClient"/> middleware to the <see cref="IChatClient"/> pipeline,
    /// automatically wiring any registered <see cref="IToolArgsDeltaExtractorFactory"/> plugins from DI.
    /// </summary>
    public static ChatClientBuilder UseMcpApps(
        this ChatClientBuilder builder,
        Action<McpAppsChatClientOptions>? configure = null,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.Use((innerClient, services) =>
        {
            var options = new McpAppsChatClientOptions();
            if (services?.GetService<IEnumerable<IToolArgsDeltaExtractorFactory>>() is { } registeredFactories)
            {
                foreach (var factory in registeredFactories)
                {
                    options.ExtractorFactories.Add(factory);
                }
            }

            configure?.Invoke(options);

            var resolvedLoggerFactory = loggerFactory
                ?? options.LoggerFactory
                ?? services?.GetService<ILoggerFactory>();

            return new McpAppsChatClient(innerClient, options, resolvedLoggerFactory);
        });
    }
}
