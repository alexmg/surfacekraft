using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Client;

namespace Surfacekraft.McpApps;

/// <summary>
/// Turnkey <see cref="IMcpAppHostBackend"/> wrapping one or more <see cref="McpClient"/> connections with
/// automatic SEP-1865 metadata discovery, <see cref="McpAppToolFilter"/> model/app visibility separation,
/// <see cref="McpAppToolWrapper"/> decoration, <see cref="IMcpAppResourceCache"/> caching for <c>ui://</c>
/// HTML bundles (invalidated on <c>notifications/resources/list_changed</c>), binary/text <c>resources/read</c>
/// support, and <see cref="McpAppHostOptions.AllowLoopbackHttpCsp"/> propagation.
/// </summary>
public sealed class McpClientAppHostBackend : IMcpAppHostBackend
{
    private readonly IMcpAppHostRegistry _registry;
    private readonly IMcpAppResourceCache _resourceCache;
    private readonly McpAppHostOptions _options;
    private readonly IMcpAppSessionAccessor? _sessionAccessor;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<string, RegisteredServer> _servers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes a new <see cref="McpClientAppHostBackend"/>.</summary>
    public McpClientAppHostBackend(
        IMcpAppHostRegistry registry,
        McpAppHostOptions? options = null,
        IMcpAppResourceCache? resourceCache = null,
        IMcpAppSessionAccessor? sessionAccessor = null,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(registry);

        _registry = registry;
        _options = options ?? new McpAppHostOptions();
        _resourceCache = resourceCache ?? new InMemoryMcpAppResourceCache();
        _sessionAccessor = sessionAccessor;
        _logger = loggerFactory is not null
            ? loggerFactory.CreateLogger<McpClientAppHostBackend>()
            : NullLogger.Instance;
    }

    /// <summary>
    /// Registers a connected <see cref="McpClient"/>, discovers its tools and SEP-1865 UI metadata,
    /// wraps UI-linked tools with <see cref="McpAppToolWrapper"/>, subscribes to
    /// <c>notifications/resources/list_changed</c> to invalidate cached <c>ui://</c> bundles, and returns the
    /// model-visible tool list (excluding app-only <c>visibility: ["app"]</c> tools).
    /// </summary>
    public async Task<IReadOnlyList<AIFunction>> RegisterClientAsync(
        string serverId,
        string serverName,
        McpClient client,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serverId);
        ArgumentException.ThrowIfNullOrWhiteSpace(serverName);
        ArgumentNullException.ThrowIfNull(client);

        var trimmedId = serverId.Trim();
        var trimmedName = serverName.Trim();
        var session = new McpAppClientSession(client, _options.ClientRequestTimeout, _options.AllowLoopbackHttpCsp);
        var tools = await client.ListToolsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

        var descriptors = new Dictionary<string, McpAppToolDescriptor>(StringComparer.Ordinal);
        var modelTools = new List<AIFunction>();

        foreach (var tool in tools)
        {
            var annotations = tool.ProtocolTool?.Annotations;
            McpAppMetadataReader.TryReadToolMetadata(tool.ProtocolTool, out var uiMetadata);

            descriptors[tool.Name] = new McpAppToolDescriptor(
                ServerId: trimmedId,
                ServerName: trimmedName,
                ToolName: tool.Name,
                ReadOnlyHint: annotations?.ReadOnlyHint,
                DestructiveHint: annotations?.DestructiveHint,
                IsVisibleToApp: McpAppToolFilter.IsVisibleToApp(uiMetadata));

            if (!McpAppToolFilter.IsVisibleToModel(uiMetadata))
            {
                continue;
            }

            AIFunction exposed = uiMetadata is not null
                ? new McpAppToolWrapper(
                    innerFunction: tool,
                    serverId: trimmedId,
                    serverName: trimmedName,
                    rawToolName: tool.Name,
                    toolMetadata: uiMetadata,
                    resourceLoader: (uri, ct) => ReadResourceAsync(trimmedId, uri, ct),
                    registry: _registry,
                    options: _options,
                    logger: _logger,
                    sessionAccessor: _sessionAccessor)
                : tool;

            modelTools.Add(exposed);
        }

        _servers[trimmedId] = new RegisteredServer(trimmedId, trimmedName, session, descriptors, modelTools);
        _resourceCache.InvalidateServer(trimmedId);
        session.SubscribeResourceListChanged(() => _resourceCache.InvalidateServer(trimmedId));
        return modelTools;
    }

    /// <summary>Returns all model-visible tools across all registered MCP servers (excluding app-only tools).</summary>
    public IReadOnlyList<AIFunction> GetModelTools()
    {
        var all = new List<AIFunction>();
        foreach (var server in _servers.Values)
        {
            all.AddRange(server.ModelTools);
        }

        return all;
    }

    /// <summary>Invalidates cached <c>ui://</c> resources for <paramref name="serverId"/>.</summary>
    public void InvalidateServerCache(string serverId) => _resourceCache.InvalidateServer(serverId);

    /// <summary>Unregisters <paramref name="serverId"/> and clears its cached resources.</summary>
    public bool UnregisterClient(string serverId)
    {
        if (string.IsNullOrWhiteSpace(serverId))
        {
            return false;
        }

        _resourceCache.InvalidateServer(serverId);
        return _servers.TryRemove(serverId.Trim(), out _);
    }

    /// <inheritdoc />
    public Task<McpAppToolDescriptor?> FindToolAsync(
        string serverId,
        string toolName,
        CancellationToken cancellationToken = default)
    {
        if (!_servers.TryGetValue(serverId, out var server) ||
            !server.Descriptors.TryGetValue(toolName, out var descriptor))
        {
            return Task.FromResult<McpAppToolDescriptor?>(null);
        }

        return Task.FromResult<McpAppToolDescriptor?>(descriptor);
    }

    /// <inheritdoc />
    public Task<McpAppToolExecutionResult> CallToolAsync(
        string serverId,
        string toolName,
        JsonObject? arguments,
        CancellationToken cancellationToken = default) =>
        _servers.TryGetValue(serverId, out var server)
            ? server.Session.CallToolAsync(toolName, arguments, cancellationToken)
            : Task.FromResult(new McpAppToolExecutionResult(
                null,
                IsError: true,
                ErrorMessage: $"MCP server '{serverId}' is not registered."));

    /// <inheritdoc />
    public async Task<McpAppResourceSnapshot?> ReadResourceAsync(
        string serverId,
        string resourceUri,
        CancellationToken cancellationToken = default)
    {
        if (_resourceCache.TryGet(serverId, resourceUri, out var cached) && cached is not null)
        {
            return cached;
        }

        if (!_servers.TryGetValue(serverId, out var server))
        {
            return null;
        }

        var snapshot = await server.Session.ReadResourceAsync(resourceUri, cancellationToken).ConfigureAwait(false);
        if (snapshot is not null)
        {
            _resourceCache.Set(serverId, resourceUri, snapshot);
        }

        return snapshot;
    }

    /// <inheritdoc />
    public Task<McpAppResourceReadResult?> ReadRawResourceAsync(
        string serverId,
        string resourceUri,
        CancellationToken cancellationToken = default) =>
        _servers.TryGetValue(serverId, out var server)
            ? server.Session.ReadRawResourceAsync(resourceUri, cancellationToken)
            : Task.FromResult<McpAppResourceReadResult?>(null);

    private sealed record RegisteredServer(
        string ServerId,
        string ServerName,
        McpAppClientSession Session,
        IReadOnlyDictionary<string, McpAppToolDescriptor> Descriptors,
        IReadOnlyList<AIFunction> ModelTools);
}
