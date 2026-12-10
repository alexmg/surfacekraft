using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Providers;

/// <summary>
/// Registered as the Playground's primary <see cref="IChatClient"/> and delegates each run
/// to the configured provider resolved from <c>forwardedProps.model</c> or <see cref="ChatOptions.ModelId"/>.
/// </summary>
public sealed class ModelProviderRoutingChatClient : IChatClient
{
    public const string ProviderIdPropertyKey = "surfacekraft.provider_id";

    private readonly IModelProviderRegistry _registry;

    public ModelProviderRoutingChatClient(IModelProviderRegistry registry)
    {
        _registry = registry;
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var (inner, forwardOptions) = ResolveTarget(options);
        return inner.GetResponseAsync(messages, forwardOptions, cancellationToken);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var (inner, forwardOptions) = ResolveTarget(options);
        return inner.GetStreamingResponseAsync(messages, forwardOptions, cancellationToken);
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        if (serviceType == typeof(ModelProviderRoutingChatClient))
        {
            return this;
        }

        var inner = _registry.ResolveChatClient(serviceKey as string, out _);
        return inner.GetService(serviceType, null)
            ?? (serviceType.IsInstanceOfType(this) ? this : null);
    }

    public void Dispose()
    {
    }

    private (IChatClient Client, ChatOptions? ForwardOptions) ResolveTarget(ChatOptions? options)
    {
        string? requestedProviderId = null;
        if (options?.AdditionalProperties is not null &&
            options.AdditionalProperties.TryGetValue(ProviderIdPropertyKey, out var propVal) &&
            propVal is string explicitProviderId &&
            !string.IsNullOrWhiteSpace(explicitProviderId))
        {
            requestedProviderId = explicitProviderId.Trim();
        }
        else if (!string.IsNullOrWhiteSpace(options?.ModelId))
        {
            requestedProviderId = options.ModelId.Trim();
        }

        var client = _registry.ResolveChatClient(requestedProviderId, out var provider);
        if (provider is null)
        {
            return (client, SanitizeOptions(options, targetModel: null));
        }

        if (!provider.Available)
        {
            throw new InvalidOperationException(
                $"Model provider '{provider.Label}' ({provider.Id}) is unavailable: {provider.UnavailableReason ?? "Incomplete configuration."}");
        }

        return (client, SanitizeOptions(options, provider.Model));
    }

    private static ChatOptions? SanitizeOptions(ChatOptions? options, string? targetModel)
    {
        if (options is null)
        {
            return null;
        }

        var cloned = options.Clone();
        cloned.AdditionalProperties?.Remove(ProviderIdPropertyKey);
        if (!string.IsNullOrWhiteSpace(targetModel))
        {
            cloned.ModelId = targetModel;
        }

        return cloned;
    }
}
