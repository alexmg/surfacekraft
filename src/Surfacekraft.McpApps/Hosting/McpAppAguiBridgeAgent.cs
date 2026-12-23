using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Surfacekraft.McpApps;

/// <summary>
/// <see cref="DelegatingAIAgent"/> that activates <see cref="McpAppEventContext"/> around any inner
/// AG-UI <see cref="AIAgent"/> (such as <c>A2uiAguiAgent</c> or <c>IntelligentUiAguiAgent</c>)
/// and interleaves live <c>mcp-app</c> <c>ACTIVITY_SNAPSHOT</c> / <c>ACTIVITY_DELTA</c> events
/// emitted by <see cref="McpAppToolWrapper"/> directly into the agent's streaming response.
/// </summary>
public sealed class McpAppAguiBridgeAgent : DelegatingAIAgent
{
    /// <summary>Initializes a new <see cref="McpAppAguiBridgeAgent"/> wrapping <paramref name="innerAgent"/>.</summary>
    public McpAppAguiBridgeAgent(AIAgent innerAgent)
        : base(innerAgent)
    {
    }

    /// <inheritdoc />
    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var updates = new List<AgentResponseUpdate>();
        await foreach (var update in RunCoreStreamingAsync(messages, session, options, cancellationToken)
            .ConfigureAwait(false))
        {
            updates.Add(update);
        }

        return updates.ToAgentResponse();
    }

    /// <inheritdoc />
    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var channel = Channel.CreateUnbounded<AgentResponseUpdate>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });

        var innerTask = Task.Run(async () =>
        {
            using var scope = McpAppEventContext.BeginScope(update => channel.Writer.TryWrite(update));
            try
            {
                await foreach (var update in InnerAgent
                    .RunStreamingAsync(messages, session, options, cancellationToken)
                    .ConfigureAwait(false))
                {
                    await channel.Writer.WriteAsync(update, cancellationToken).ConfigureAwait(false);
                }

                channel.Writer.TryComplete();
            }
            catch (Exception ex)
            {
                channel.Writer.TryComplete(ex);
            }
        }, CancellationToken.None);

        await foreach (var update in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            yield return update;
        }

        await innerTask.ConfigureAwait(false);
    }
}
