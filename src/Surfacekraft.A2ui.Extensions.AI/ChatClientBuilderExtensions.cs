using Surfacekraft.A2ui.AgentSdk.Processor;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Extension methods for adding <see cref="A2uiChatClient"/> middleware to a <see cref="ChatClientBuilder"/> pipeline.
/// </summary>
public static class ChatClientBuilderExtensions
{
    /// <summary>
    /// Adds <see cref="A2uiChatClient"/> middleware to the chat client pipeline using pre-built <paramref name="options"/>.
    /// </summary>
    public static ChatClientBuilder UseA2ui(
        this ChatClientBuilder builder,
        A2uiChatClientOptions options,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(options);

        return builder.Use((innerClient, services) =>
        {
            var resolvedLoggerFactory = loggerFactory
                ?? options.LoggerFactory
                ?? services.GetService(typeof(ILoggerFactory)) as ILoggerFactory;
            return new A2uiChatClient(innerClient, options, resolvedLoggerFactory);
        });
    }

    /// <summary>
    /// Adds <see cref="A2uiChatClient"/> middleware to the chat client pipeline, resolving <see cref="A2uiGenerator"/>
    /// and <see cref="ILoggerFactory"/> from DI when available and applying optional <paramref name="configure"/>.
    /// </summary>
    public static ChatClientBuilder UseA2ui(
        this ChatClientBuilder builder,
        Action<A2uiChatClientOptions>? configure = null,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.Use((innerClient, services) =>
        {
            var options = services.GetService(typeof(A2uiChatClientOptions)) is A2uiChatClientOptions existing
                ? existing.Clone()
                : new A2uiChatClientOptions();

            if (options.Generator is null &&
                services.GetService(typeof(A2uiGenerator)) is A2uiGenerator resolvedGenerator)
            {
                options.Generator = resolvedGenerator;
            }

            configure?.Invoke(options);

            var resolvedLoggerFactory = loggerFactory
                ?? options.LoggerFactory
                ?? services.GetService(typeof(ILoggerFactory)) as ILoggerFactory;

            return new A2uiChatClient(innerClient, options, resolvedLoggerFactory);
        });
    }

    /// <summary>
    /// Adds <see cref="A2uiChatClient"/> middleware backed by <paramref name="generator"/> to the chat client pipeline.
    /// </summary>
    public static ChatClientBuilder UseA2ui(
        this ChatClientBuilder builder,
        A2uiGenerator generator,
        Action<A2uiChatClientOptions>? configure = null,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(generator);

        return builder.UseA2ui(
            options =>
            {
                options.Generator = generator;
                configure?.Invoke(options);
            },
            loggerFactory);
    }
}
