using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Agent;

internal sealed class UnconfiguredChatClient : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(
            "OpenAI endpoint is not configured. Set OPENAI_ENDPOINT, OPENAI_MODEL, and OPENAI_API_KEY.");

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        throw new InvalidOperationException(
            "OpenAI endpoint is not configured. Set OPENAI_ENDPOINT, OPENAI_MODEL, and OPENAI_API_KEY.");
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
