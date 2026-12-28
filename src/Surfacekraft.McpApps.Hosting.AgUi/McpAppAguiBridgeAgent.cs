using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.Abstractions;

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
    private readonly IMcpAppModelContextStore? _modelContextStore;
    private readonly IMcpAppSessionAccessor? _sessionAccessor;

    /// <summary>Initializes a new <see cref="McpAppAguiBridgeAgent"/> wrapping <paramref name="innerAgent"/>.</summary>
    public McpAppAguiBridgeAgent(
        AIAgent innerAgent,
        McpAppHostOptions? options = null,
        IMcpAppModelContextStore? modelContextStore = null,
        IMcpAppSessionAccessor? sessionAccessor = null)
        : base(innerAgent)
    {
        _options = options ?? new McpAppHostOptions();
        _modelContextStore = modelContextStore;
        _sessionAccessor = sessionAccessor;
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
        var mcpAppSeen = new StrongBox<bool>();

        // Applies McpAppHostOptions.CollisionPolicy: once an mcp-app activity was emitted this turn, secondary
        // A2UI / Intelligent UI activity frames are dropped (assistant text is never affected).
        bool ShouldSuppress(AgentResponseUpdate update)
        {
            if (_options.CollisionPolicy == McpAppCollisionPolicy.AllowBoth)
            {
                return false;
            }

            var activityType = AguiConversationInspector.GetActivityType(update);
            if (activityType is null)
            {
                return false;
            }

            if (string.Equals(activityType, AguiConversationInspector.McpAppActivityType, StringComparison.Ordinal))
            {
                Volatile.Write(ref mcpAppSeen.Value, true);
                return false;
            }

            return Volatile.Read(ref mcpAppSeen.Value);
        }

        void EmitFromContent(AIContent content)
        {
            foreach (var aguiUpdate in TranslateContent(content, emittedSnapshots, _options))
            {
                if (!ShouldSuppress(aguiUpdate))
                {
                    channel.Writer.TryWrite(aguiUpdate);
                }
            }
        }

        var effectiveMessages = InjectActiveModelContext(messages, options);

        // Linked so abandoning enumeration (client disconnect, early break) stops the producer instead of leaving it
        // running and buffering into the unbounded channel.
        using var producerCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var producerToken = producerCts.Token;

        var innerTask = Task.Run(async () =>
        {
            using var scope = McpAppEventContext.BeginScope(EmitFromContent);
            try
            {
                await foreach (var update in InnerAgent
                    .RunStreamingAsync(effectiveMessages, session, options, producerToken)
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
                                    if (!ShouldSuppress(translated))
                                    {
                                        await channel.Writer.WriteAsync(translated, producerToken).ConfigureAwait(false);
                                    }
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
                                producerToken).ConfigureAwait(false);
                        }
                    }
                    else if (!ShouldSuppress(update))
                    {
                        await channel.Writer.WriteAsync(update, producerToken).ConfigureAwait(false);
                    }
                }

                channel.Writer.TryComplete();
            }
            catch (Exception ex)
            {
                channel.Writer.TryComplete(ex);
            }
        }, CancellationToken.None);

        try
        {
            await foreach (var update in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                yield return update;
            }
        }
        finally
        {
            await producerCts.CancelAsync().ConfigureAwait(false);
            try
            {
                await innerTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected when the consumer stopped early.
            }
        }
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
                    result.ErrorMessage,
                    result.IsCancelled);
                yield break;
        }
    }

    private IEnumerable<ChatMessage> InjectActiveModelContext(
        IEnumerable<ChatMessage> messages,
        AgentRunOptions? options)
    {
        if (_modelContextStore is null)
        {
            return messages;
        }

        string? threadId = null;
        if (options is ChatClientAgentRunOptions { ChatOptions: { } runChatOptions } &&
            runChatOptions.TryGetRunAgentInput(out var runInput))
        {
            threadId = runInput?.ThreadId;
        }

        var sessionKey = _sessionAccessor?.GetCurrentSessionKey();
        var primaryKey = ResolveModelContextScopeKey(sessionKey, threadId);
        var formatted = _modelContextStore.FormatPromptContext(primaryKey);
        if (string.IsNullOrWhiteSpace(formatted) && !string.IsNullOrWhiteSpace(threadId))
        {
            var fallbackKey = ResolveModelContextScopeKey(sessionKey, threadId: null);
            if (!string.Equals(fallbackKey, primaryKey, StringComparison.Ordinal))
            {
                formatted = _modelContextStore.FormatPromptContext(fallbackKey);
            }
        }

        if (string.IsNullOrWhiteSpace(formatted))
        {
            return messages;
        }

        var list = messages.ToList();
        list.Insert(0, new ChatMessage(ChatRole.System, formatted));

        // Inner agents that rebuild their prompt from RunAgentInput (such as the Intelligent UI widget agent) read this key.
        if (options is ChatClientAgentRunOptions { ChatOptions: { } runOptions })
        {
            runOptions.AdditionalProperties ??= [];
            runOptions.AdditionalProperties[AguiConversationInspector.ExtraContextPropertyKey] = formatted;
        }

        return list;
    }

    internal static string ResolveModelContextScopeKey(string? sessionKey, string? threadId)
    {
        if (!string.IsNullOrWhiteSpace(sessionKey) && !string.IsNullOrWhiteSpace(threadId))
        {
            return $"{sessionKey.Trim()}|thread:{threadId.Trim()}";
        }

        if (!string.IsNullOrWhiteSpace(threadId))
        {
            return $"thread:{threadId.Trim()}";
        }

        return !string.IsNullOrWhiteSpace(sessionKey) ? sessionKey.Trim() : "default";
    }
}
