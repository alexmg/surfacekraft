using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Surfacekraft.Abstractions;

namespace Surfacekraft.McpApps;

/// <summary>
/// Transport-neutral <see cref="DelegatingChatClient"/> middleware for MCP Apps (SEP-1865).
/// Activates <see cref="McpAppEventContext"/> around <see cref="DelegatingChatClient.InnerClient"/> so
/// <see cref="McpAppToolWrapper"/> invocations stream live <see cref="McpAppLaunchContent"/> and
/// <see cref="McpAppResultContent"/> items directly inside <see cref="ChatResponseUpdate.Contents"/>,
/// and optionally inspects live <see cref="ToolArgsDeltaContent"/> fragments to pre-fetch <c>ui://</c>
/// resources and emit <see cref="McpAppToolInputPartialContent"/> updates.
/// </summary>
public sealed class McpAppsChatClient : DelegatingChatClient
{
    private readonly McpAppsChatClientOptions _options;
    private readonly ILogger _logger;

    /// <summary>Initializes a new <see cref="McpAppsChatClient"/>.</summary>
    public McpAppsChatClient(
        IChatClient innerClient,
        McpAppsChatClientOptions? options = null,
        ILoggerFactory? loggerFactory = null)
        : base(innerClient)
    {
        _options = (options ?? new McpAppsChatClientOptions()).Clone();
        var resolvedFactory = loggerFactory ?? _options.LoggerFactory;
        _logger = resolvedFactory is not null
            ? resolvedFactory.CreateLogger<McpAppsChatClient>()
            : NullLogger.Instance;
    }

    /// <inheritdoc />
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        messages = InjectModelContext(messages, options);

        // Preserve non-streaming calls on the inner client (for example routers, health checks, and
        // non-streaming OpenAI Chat/Responses stubs) instead of forcing them through SSE streaming.
        if (McpAppEventContext.HasActiveSink)
        {
            return await InnerClient.GetResponseAsync(messages, options, cancellationToken)
                .ConfigureAwait(false);
        }

        var emitted = new List<AIContent>();
        ChatResponse response;
        using (McpAppEventContext.BeginScope(content =>
        {
            lock (emitted)
            {
                emitted.Add(content);
            }
        }))
        {
            response = await InnerClient.GetResponseAsync(messages, options, cancellationToken)
                .ConfigureAwait(false);
        }

        if (emitted.Count > 0)
        {
            response.Messages.Add(new ChatMessage(ChatRole.Assistant, emitted));
        }

        return response;
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        messages = InjectModelContext(messages, options);

        var channel = Channel.CreateUnbounded<ChatResponseUpdate>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });

        var mcpAppWrappers = IndexMcpAppWrappers(options);
        var forwardToOuterSink = McpAppEventContext.HasActiveSink;

        // Linked so abandoning enumeration (early break, disconnect) stops the producer instead of leaving it
        // running and buffering into the unbounded channel.
        using var producerCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var producerToken = producerCts.Token;

        var innerTask = Task.Run(async () =>
        {
            // When hosted inside an outer McpAppEventContext scope (such as McpAppAguiBridgeAgent),
            // keep that scope active so tool-input-partial, preflight state, launch, and result events
            // all flow through the single outer sink without shadowing it.
            using var scope = forwardToOuterSink
                ? null
                : McpAppEventContext.BeginScope(content =>
                    channel.Writer.TryWrite(new ChatResponseUpdate(ChatRole.Assistant, [content])));

            var extractor = _options.EnablePartialToolInputStreaming && mcpAppWrappers.Count > 0
                ? CompositeToolArgsDeltaExtractor.FromFactories(
                    _options.ExtractorFactories,
                    _options.IncludeJsonElementExtractor)
                : null;
            var knownToolNames = new Dictionary<string, string>(StringComparer.Ordinal);
            var activePartials = new Dictionary<string, ActivePartialCall>(StringComparer.Ordinal);

            try
            {
                await foreach (var update in InnerClient
                    .GetStreamingResponseAsync(messages, options, producerToken)
                    .ConfigureAwait(false))
                {
                    if (extractor is not null)
                    {
                        await ProcessPartialDeltasAsync(
                            update,
                            extractor,
                            mcpAppWrappers,
                            knownToolNames,
                            activePartials,
                            channel.Writer,
                            forwardToOuterSink,
                            producerToken).ConfigureAwait(false);
                    }

                    await channel.Writer.WriteAsync(update, producerToken).ConfigureAwait(false);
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

    private IEnumerable<ChatMessage> InjectModelContext(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options)
    {
        if (_options.ModelContextStore is { } contextStore &&
            contextStore.FormatPromptContext(_options.ModelContextScopeKeyResolver?.Invoke(options) ?? "default") is { Length: > 0 } activeContext)
        {
            return [new ChatMessage(ChatRole.System, activeContext), .. messages];
        }

        return messages;
    }

    private async Task ProcessPartialDeltasAsync(
        ChatResponseUpdate update,
        CompositeToolArgsDeltaExtractor extractor,
        Dictionary<string, McpAppToolWrapper> mcpAppWrappers,
        Dictionary<string, string> knownToolNames,
        Dictionary<string, ActivePartialCall> activePartials,
        ChannelWriter<ChatResponseUpdate> writer,
        bool forwardToOuterSink,
        CancellationToken cancellationToken)
    {
        foreach (var delta in extractor.Extract(update))
        {
            if (!string.IsNullOrEmpty(delta.ToolName))
            {
                knownToolNames[delta.CallId] = delta.ToolName;
            }

            if (!knownToolNames.TryGetValue(delta.CallId, out var toolName) ||
                !mcpAppWrappers.TryGetValue(toolName, out var wrapper))
            {
                continue;
            }

            if (!activePartials.TryGetValue(delta.CallId, out var partial))
            {
                var appId = McpAppToolWrapper.GenerateOpaqueAppId();
                var prefetchTask = PrefetchSafeAsync(wrapper, cancellationToken);
                partial = new ActivePartialCall(appId, delta.CallId, toolName, wrapper, prefetchTask);
                activePartials[delta.CallId] = partial;
                McpAppEventContext.EnqueuePreflight(toolName, appId, prefetchTask, snapshotAlreadyEmitted: false);
            }

            if (!string.IsNullOrEmpty(delta.ArgumentsDelta))
            {
                partial.Buffer.Append(delta.ArgumentsDelta);
            }

            McpAppInvocationRecord? registeredRecord = null;
            if (!partial.RecordRegistered && partial.PrefetchTask.IsCompletedSuccessfully)
            {
                var resource = await partial.PrefetchTask.ConfigureAwait(false);
                if (resource is not null)
                {
                    var issues = McpAppCspBuilder.ValidateResourcePayload(resource.ResourceUri, resource.Html);
                    if (!issues.Any(static i => i.Severity == McpAppValidationSeverity.Error))
                    {
                        registeredRecord = wrapper.RegisterInvocation(partial.AppId, resource);
                        partial.RecordRegistered = true;
                        partial.RegisteredRecord = registeredRecord;
                    }
                }
            }
            else
            {
                registeredRecord = partial.RegisteredRecord;
            }

            var accumulated = partial.Buffer.ToString();
            var parsedObj = TryParseJsonObject(accumulated);

            var content = new McpAppToolInputPartialContent(
                appId: partial.AppId,
                callId: partial.CallId,
                serverId: wrapper.ServerId,
                serverName: wrapper.ServerName,
                toolName: wrapper.RawToolName,
                partialArgumentsJson: accumulated,
                record: registeredRecord,
                partialArguments: parsedObj,
                isFinal: delta.IsCompleted);

            if (forwardToOuterSink)
            {
                McpAppEventContext.TryEmit(content);
            }
            else
            {
                await writer.WriteAsync(
                    new ChatResponseUpdate(ChatRole.Assistant, [content]),
                    cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<McpAppResourceSnapshot?> PrefetchSafeAsync(
        McpAppToolWrapper wrapper,
        CancellationToken cancellationToken)
    {
        try
        {
            return await wrapper.LoadResourceAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogDebug(
                ex,
                "Early prefetch of MCP App resource '{ResourceUri}' for tool '{ToolName}' failed; will retry on invocation.",
                wrapper.ToolMetadata.ResourceUri,
                wrapper.RawToolName);
            return null;
        }
    }

    private static Dictionary<string, McpAppToolWrapper> IndexMcpAppWrappers(ChatOptions? options)
    {
        var map = new Dictionary<string, McpAppToolWrapper>(StringComparer.Ordinal);
        if (options?.Tools is not { Count: > 0 } tools)
        {
            return map;
        }

        foreach (var tool in tools)
        {
            if (tool is McpAppToolWrapper wrapper)
            {
                map[wrapper.Name] = wrapper;
            }
        }

        return map;
    }

    private static JsonObject? TryParseJsonObject(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(raw) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class ActivePartialCall(
        string appId,
        string callId,
        string exposedToolName,
        McpAppToolWrapper wrapper,
        Task<McpAppResourceSnapshot?> prefetchTask)
    {
        public string AppId { get; } = appId;
        public string CallId { get; } = callId;
        public string ExposedToolName { get; } = exposedToolName;
        public McpAppToolWrapper Wrapper { get; } = wrapper;
        public Task<McpAppResourceSnapshot?> PrefetchTask { get; } = prefetchTask;
        public StringBuilder Buffer { get; } = new();
        public bool RecordRegistered { get; set; }
        public McpAppInvocationRecord? RegisteredRecord { get; set; }
    }
}
