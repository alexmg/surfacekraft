using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// <see cref="ChatClientBuilder"/> extensions for registering <see cref="IntelligentUiChatClient"/> middleware.
/// </summary>
public static class IntelligentUiChatClientBuilderExtensions
{
    /// <summary>
    /// Adds <see cref="IntelligentUiChatClient"/> middleware to the <see cref="IChatClient"/> pipeline,
    /// automatically wiring any registered <see cref="IToolArgsDeltaExtractorFactory"/> plugins from DI.
    /// </summary>
    public static ChatClientBuilder UseIntelligentUi(
        this ChatClientBuilder builder,
        Action<IntelligentUiChatClientOptions>? configure = null,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.Use((innerClient, services) =>
        {
            var options = new IntelligentUiChatClientOptions();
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

            return new IntelligentUiChatClient(innerClient, options, resolvedLoggerFactory);
        });
    }
}
