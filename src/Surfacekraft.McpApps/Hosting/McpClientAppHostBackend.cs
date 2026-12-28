using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Surfacekraft.McpApps;

/// <summary>
/// Turnkey <see cref="IMcpAppHostBackend"/> wrapping one or more <see cref="McpClient"/> connections with
/// automatic SEP-1865 metadata discovery, <see cref="McpAppToolFilter"/> model/app visibility separation,
/// <see cref="McpAppToolWrapper"/> decoration, <see cref="IMcpAppResourceCache"/> caching for <c>ui://</c>
/// HTML bundles, binary/text <c>resources/read</c> support, and <see cref="McpAppHostOptions.AllowLoopbackHttpCsp"/>
/// propagation.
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
    /// wraps UI-linked tools with <see cref="McpAppToolWrapper"/>, and returns the model-visible tool list
    /// (excluding app-only <c>visibility: ["app"]</c> tools).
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

        _servers[trimmedId] = new RegisteredServer(trimmedId, trimmedName, client, descriptors, modelTools);
        _resourceCache.InvalidateServer(trimmedId);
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
    public async Task<McpAppToolExecutionResult> CallToolAsync(
        string serverId,
        string toolName,
        JsonObject? arguments,
        CancellationToken cancellationToken = default)
    {
        if (!_servers.TryGetValue(serverId, out var server))
        {
            return new McpAppToolExecutionResult(null, IsError: true, ErrorMessage: $"MCP server '{serverId}' is not registered.");
        }

        Dictionary<string, object?>? argDict = null;
        if (arguments is { Count: > 0 })
        {
            argDict = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var (key, value) in arguments)
            {
                if (value is null)
                {
                    argDict[key] = null;
                }
                else
                {
                    using var doc = JsonDocument.Parse(value.ToJsonString());
                    argDict[key] = doc.RootElement.Clone();
                }
            }
        }

        var callResult = await server.Client.CallToolAsync(
            toolName,
            arguments: argDict,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        var (node, isError) = McpAppToolWrapper.ConvertToolResultToJson(callResult);
        return new McpAppToolExecutionResult(node, isError);
    }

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

        var result = await server.Client.ReadResourceAsync(resourceUri, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var textContent = result.Contents?.OfType<TextResourceContents>().FirstOrDefault();
        if (textContent is null || string.IsNullOrWhiteSpace(textContent.Text))
        {
            return null;
        }

        var mimeType = string.IsNullOrWhiteSpace(textContent.MimeType)
            ? McpAppConstants.HtmlMimeType
            : textContent.MimeType;
        var meta = McpAppMetadataReader.ReadResourceMetadata(textContent.Meta);
        var csp = McpAppCspBuilder.Build(meta, allowLoopbackHttp: _options.AllowLoopbackHttpCsp);

        var snapshot = new McpAppResourceSnapshot(
            ResourceUri: textContent.Uri ?? resourceUri,
            Html: textContent.Text,
            MimeType: mimeType,
            Metadata: meta,
            Csp: csp);

        _resourceCache.Set(serverId, resourceUri, snapshot);
        return snapshot;
    }

    /// <inheritdoc />
    public async Task<McpAppResourceReadResult?> ReadRawResourceAsync(
        string serverId,
        string resourceUri,
        CancellationToken cancellationToken = default)
    {
        if (!_servers.TryGetValue(serverId, out var server))
        {
            return null;
        }

        var result = await server.Client.ReadResourceAsync(resourceUri, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var first = result.Contents?.FirstOrDefault();
        if (first is TextResourceContents textContent)
        {
            return new McpAppResourceReadResult(
                Uri: textContent.Uri ?? resourceUri,
                MimeType: textContent.MimeType,
                Text: textContent.Text);
        }

        if (first is BlobResourceContents blobContent)
        {
            var base64 = !blobContent.Blob.IsEmpty
                ? Encoding.UTF8.GetString(blobContent.Blob.Span)
                : !blobContent.DecodedData.IsEmpty
                    ? Convert.ToBase64String(blobContent.DecodedData.Span)
                    : string.Empty;
            return new McpAppResourceReadResult(
                Uri: blobContent.Uri ?? resourceUri,
                MimeType: blobContent.MimeType,
                BlobBase64: base64);
        }

        return null;
    }

    private sealed record RegisteredServer(
        string ServerId,
        string ServerName,
        McpClient Client,
        IReadOnlyDictionary<string, McpAppToolDescriptor> Descriptors,
        IReadOnlyList<AIFunction> ModelTools);
}
