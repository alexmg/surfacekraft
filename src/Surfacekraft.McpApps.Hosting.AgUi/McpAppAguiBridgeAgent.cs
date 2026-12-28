using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Surfacekraft.McpApps.Hosting.AgUi;

/// <summary>
/// <see cref="DelegatingAIAgent"/> that activates <see cref="McpAppEventContext"/> around any inner
/// AG-UI <see cref="AIAgent"/> (such as <c>A2uiAguiAgent</c> or <c>IntelligentUiAguiAgent</c>)
/// and translates transport-neutral MCP App <see cref="AIContent"/> events
/// (<see cref="McpAppToolInputPartialContent"/>, <see cref="McpAppLaunchContent"/>,
/// <see cref="McpAppResultContent"/>) into live AG-UI <c>mcp-app</c> <c>ACTIVITY_SNAPSHOT</c> /
/// <c>ACTIVITY_DELTA</c> updates interleaved into the agent's streaming response.
/// </summary>
public sealed class McpAppAguiBridgeAgent : DelegatingAIAgent
{
    private readonly McpAppHostOptions _options;

    /// <summary>Initializes a new <see cref="McpAppAguiBridgeAgent"/> wrapping <paramref name="innerAgent"/>.</summary>
    public McpAppAguiBridgeAgent(AIAgent innerAgent, McpAppHostOptions? options = null)
        : base(innerAgent)
    {
        _options = options ?? new McpAppHostOptions();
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

        var emittedSnapshots = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);

        void EmitFromContent(AIContent content)
        {
            foreach (var aguiUpdate in TranslateContent(content, emittedSnapshots, _options))
            {
                channel.Writer.TryWrite(aguiUpdate);
            }
        }

        var innerTask = Task.Run(async () =>
        {
            using var scope = McpAppEventContext.BeginScope(EmitFromContent);
            try
            {
                await foreach (var update in InnerAgent
                    .RunStreamingAsync(messages, session, options, cancellationToken)
                    .ConfigureAwait(false))
                {
                    if (update.Contents is { Count: > 0 } contents &&
                        contents.Any(static c => c is McpAppToolInputPartialContent or McpAppLaunchContent or McpAppResultContent))
                    {
                        var passthrough = new List<AIContent>();
                        foreach (var item in contents)
                        {
                            if (item is McpAppToolInputPartialContent or McpAppLaunchContent or McpAppResultContent)
                            {
                                foreach (var translated in TranslateContent(item, emittedSnapshots, _options))
                                {
                                    await channel.Writer.WriteAsync(translated, cancellationToken).ConfigureAwait(false);
                                }
                            }
                            else
                            {
                                passthrough.Add(item);
                            }
                        }

                        if (passthrough.Count > 0)
                        {
                            await channel.Writer.WriteAsync(
                                new AgentResponseUpdate(update.Role ?? ChatRole.Assistant, passthrough)
                                {
                                    MessageId = update.MessageId,
                                    AuthorName = update.AuthorName,
                                    ResponseId = update.ResponseId,
                                    CreatedAt = update.CreatedAt,
                                },
                                cancellationToken).ConfigureAwait(false);
                        }
                    }
                    else
                    {
                        await channel.Writer.WriteAsync(update, cancellationToken).ConfigureAwait(false);
                    }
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

    private static IEnumerable<AgentResponseUpdate> TranslateContent(
        AIContent content,
        ConcurrentDictionary<string, byte> emittedSnapshots,
        McpAppHostOptions defaultOptions)
    {
        switch (content)
        {
            case McpAppToolInputPartialContent partial:
                if (partial.Record is not null && emittedSnapshots.TryAdd(partial.AppId, 0))
                {
                    yield return McpAppSurfaceEmitter.ActivitySnapshot(
                        partial.Record,
                        partial.PartialArguments,
                        defaultOptions,
                        initialStatus: "streaming_input");
                }

                if (emittedSnapshots.ContainsKey(partial.AppId))
                {
                    yield return McpAppSurfaceEmitter.ToolInputPartialDelta(
                        partial.AppId,
                        partial.PartialArgumentsJson,
                        partial.PartialArguments);
                }
                yield break;

            case McpAppLaunchContent launch:
                if (emittedSnapshots.TryAdd(launch.Record.AppId, 0))
                {
                    yield return McpAppSurfaceEmitter.ActivitySnapshot(
                        launch.Record,
                        launch.ToolInput,
                        launch.Options,
                        initialStatus: "loading");
                }
                else
                {
                    yield return McpAppSurfaceEmitter.ToolInputFinalDelta(
                        launch.Record.AppId,
                        launch.ToolInput);
                }
                yield break;

            case McpAppResultContent result:
                yield return McpAppSurfaceEmitter.ToolResultDelta(
                    result.AppId,
                    result.ToolResult,
                    result.IsError,
                    result.ErrorMessage);
                yield break;
        }
    }
}
