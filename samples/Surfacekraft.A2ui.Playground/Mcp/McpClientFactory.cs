using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Protocol;
using Surfacekraft.McpApps;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Default <see cref="IMcpClientFactory"/> using <see cref="ModelContextProtocol"/>
/// <see cref="StdioClientTransport"/> and <see cref="HttpClientTransport"/> (Streamable HTTP / SSE).
/// </summary>
public sealed class McpClientFactory(
    ILoggerFactory loggerFactory,
    McpAppHostOptions? mcpAppOptions = null) : IMcpClientFactory
{
    private readonly ILoggerFactory _loggerFactory = loggerFactory;
    private readonly ILogger<McpClientFactory> _logger = loggerFactory.CreateLogger<McpClientFactory>();
    private readonly bool _allowLoopbackHttpCsp = mcpAppOptions?.AllowLoopbackHttpCsp ?? false;

    public async Task<IMcpClientHandle> ConnectAsync(
        McpServerDefinition definition,
        TimeSpan connectTimeout,
        TimeSpan toolTimeout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var warnings = new List<string>();
        var unresolvedVars = new HashSet<string>(StringComparer.Ordinal);
        var effectiveConnectTimeout = connectTimeout > TimeSpan.Zero ? connectTimeout : TimeSpan.FromSeconds(30);

        IHost? inProcessServerHost = null;
        IClientTransport transport;

        if (string.Equals(definition.Id, McpServerRegistryService.BuiltInMcpAppsDemoId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(definition.Command, McpServerRegistryService.BuiltInInProcessCommand, StringComparison.Ordinal))
        {
            var clientToServer = new Pipe();
            var serverToClient = new Pipe();

            var hostBuilder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings
            {
                DisableDefaults = true,
            });
            hostBuilder.Services.AddSingleton(_loggerFactory);
            hostBuilder.Services
                .AddMcpServer(options =>
                {
                    options.ServerInfo = new()
                    {
                        Name = "surfacekraft-demo-mcp-apps",
                        Version = "1.0.0",
                    };
                })
                .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
                .WithTools<BuiltInFeatureFlagAppTools>()
                .WithResources<BuiltInFeatureFlagAppResources>()
                .WithMcpApps();

            inProcessServerHost = hostBuilder.Build();
            transport = new StreamClientTransport(
                clientToServer.Writer.AsStream(),
                serverToClient.Reader.AsStream(),
                _loggerFactory);
        }
        else
        {
            transport = definition.Transport switch
            {
                McpTransportKind.Stdio => BuildStdioTransport(definition, unresolvedVars),
                McpTransportKind.Http => BuildHttpTransport(definition, effectiveConnectTimeout, unresolvedVars),
                _ => throw new InvalidOperationException($"Unsupported MCP transport '{definition.Transport}'."),
            };
        }

        if (unresolvedVars.Count > 0)
        {
            var list = string.Join(", ", unresolvedVars.OrderBy(v => v, StringComparer.Ordinal).Select(v => $"${{{v}}}"));
            warnings.Add($"Unresolved environment variable(s): {list}.");
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(effectiveConnectTimeout);

        McpClient? client = null;
        try
        {
            if (inProcessServerHost is not null)
            {
                await inProcessServerHost.StartAsync(timeoutCts.Token).ConfigureAwait(false);
            }

            var clientOptions = new McpClientOptions
            {
                Capabilities = McpAppMetadataReader.CreateClientCapabilities(),
            };
            client = await McpClient.CreateAsync(transport, clientOptions, _loggerFactory, timeoutCts.Token)
                .ConfigureAwait(false);
            var tools = await client.ListToolsAsync(cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            var discovered = new List<McpDiscoveredTool>(tools.Count);
            foreach (var tool in tools.OrderBy(t => t.Name, StringComparer.Ordinal))
            {
                var annotations = tool.ProtocolTool?.Annotations;
                McpAppMetadataReader.TryReadToolMetadata(tool.ProtocolTool, out var uiMetadata);
                var wrapped = new TracedCustomMcpTool(
                    innerFunction: tool,
                    serverId: definition.Id,
                    serverName: definition.Name,
                    rawToolName: tool.Name,
                    exposedName: tool.Name,
                    toolTimeout: toolTimeout);

                discovered.Add(new McpDiscoveredTool(
                    Function: wrapped,
                    Name: tool.Name,
                    Title: tool.Title ?? annotations?.Title,
                    Description: tool.Description,
                    ReadOnlyHint: annotations?.ReadOnlyHint,
                    DestructiveHint: annotations?.DestructiveHint,
                    IdempotentHint: annotations?.IdempotentHint,
                    OpenWorldHint: annotations?.OpenWorldHint,
                    UiMetadata: uiMetadata));
            }

            return new McpClientHandle(client, discovered, warnings, toolTimeout, _allowLoopbackHttpCsp, inProcessServerHost);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            if (client is not null)
            {
                await DisposeQuietlyAsync(client).ConfigureAwait(false);
            }

            await DisposeHostQuietlyAsync(inProcessServerHost).ConfigureAwait(false);

            throw new TimeoutException(
                $"Timed out connecting to MCP server '{definition.Name}' after {(int)effectiveConnectTimeout.TotalSeconds}s.");
        }
        catch
        {
            if (client is not null)
            {
                await DisposeQuietlyAsync(client).ConfigureAwait(false);
            }

            await DisposeHostQuietlyAsync(inProcessServerHost).ConfigureAwait(false);

            throw;
        }
    }

    private StdioClientTransport BuildStdioTransport(
        McpServerDefinition definition,
        HashSet<string> unresolvedVars)
    {
        if (string.IsNullOrWhiteSpace(definition.Command))
        {
            throw new InvalidOperationException("Stdio MCP server requires a non-empty command.");
        }

        var expandedArgs = definition.Args
            .Select(arg => McpSecretHelper.ExpandEnvironmentVariables(arg, unresolvedVars))
            .ToList();

        var envVars = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (key, rawVal) in definition.Env)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            envVars[key] = McpSecretHelper.ExpandEnvironmentVariables(rawVal, unresolvedVars);
        }

        var workingDir = string.IsNullOrWhiteSpace(definition.WorkingDirectory)
            ? null
            : McpSecretHelper.ExpandEnvironmentVariables(definition.WorkingDirectory.Trim(), unresolvedVars);

        if (!string.IsNullOrWhiteSpace(workingDir) && !Directory.Exists(workingDir))
        {
            throw new DirectoryNotFoundException($"Working directory not found: {workingDir}");
        }

        var serverName = definition.Name;
        var options = new StdioClientTransportOptions
        {
            Name = $"mcp-{definition.Id}",
            Command = McpSecretHelper.ExpandEnvironmentVariables(definition.Command.Trim(), unresolvedVars),
            Arguments = expandedArgs,
            WorkingDirectory = workingDir,
            InheritEnvironmentVariables = true,
            EnvironmentVariables = envVars.Count > 0 ? envVars : null,
            StandardErrorLines = line =>
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    _logger.LogDebug("[mcp:{Server}] {Line}", serverName, line);
                }
            },
        };

        return new StdioClientTransport(options, _loggerFactory);
    }

    private HttpClientTransport BuildHttpTransport(
        McpServerDefinition definition,
        TimeSpan connectTimeout,
        HashSet<string> unresolvedVars)
    {
        if (string.IsNullOrWhiteSpace(definition.Url))
        {
            throw new InvalidOperationException("HTTP MCP server requires a non-empty URL.");
        }

        var expandedUrl = McpSecretHelper.ExpandEnvironmentVariables(definition.Url.Trim(), unresolvedVars);
        if (!Uri.TryCreate(expandedUrl, UriKind.Absolute, out var endpoint) ||
            (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException($"Invalid MCP server URL '{definition.Url}'. Expected an absolute http:// or https:// URL.");
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, rawVal) in definition.Headers)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            headers[key.Trim()] = McpSecretHelper.ExpandEnvironmentVariables(rawVal, unresolvedVars);
        }

        var transportMode = definition.HttpMode switch
        {
            McpHttpMode.StreamableHttp => HttpTransportMode.StreamableHttp,
            McpHttpMode.Sse => HttpTransportMode.Sse,
            _ => HttpTransportMode.AutoDetect,
        };

        var options = new HttpClientTransportOptions
        {
            Name = $"mcp-{definition.Id}",
            Endpoint = endpoint,
            TransportMode = transportMode,
            ConnectionTimeout = connectTimeout,
            AdditionalHeaders = headers.Count > 0 ? headers : null,
        };

        return new HttpClientTransport(options, _loggerFactory);
    }

    private async Task DisposeQuietlyAsync(McpClient client)
    {
        try
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error disposing McpClient after connection failure.");
        }
    }

    private async Task DisposeHostQuietlyAsync(IHost? host)
    {
        if (host is null)
        {
            return;
        }

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await host.StopAsync(cts.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error stopping in-process MCP server host.");
        }
        finally
        {
            host.Dispose();
        }
    }

    private sealed class McpClientHandle(
        McpClient client,
        IReadOnlyList<McpDiscoveredTool> tools,
        IReadOnlyList<string> warnings,
        TimeSpan toolTimeout,
        bool allowLoopbackHttpCsp,
        IHost? inProcessServerHost = null) : IMcpClientHandle
    {
        public IReadOnlyList<McpDiscoveredTool> Tools { get; } = tools;
        public IReadOnlyList<string> Warnings { get; } = warnings;

        public async Task<McpAppResourceSnapshot?> ReadResourceAsync(
            string resourceUri,
            CancellationToken cancellationToken = default)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(toolTimeout > TimeSpan.Zero ? toolTimeout : TimeSpan.FromSeconds(30));

            var result = await client.ReadResourceAsync(resourceUri, cancellationToken: timeoutCts.Token)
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
            var csp = McpAppCspBuilder.Build(meta, allowLoopbackHttp: allowLoopbackHttpCsp);

            return new McpAppResourceSnapshot(
                ResourceUri: textContent.Uri ?? resourceUri,
                Html: textContent.Text,
                MimeType: mimeType,
                Metadata: meta,
                Csp: csp);
        }

        public async Task<McpAppResourceReadResult?> ReadRawResourceAsync(
            string resourceUri,
            CancellationToken cancellationToken = default)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(toolTimeout > TimeSpan.Zero ? toolTimeout : TimeSpan.FromSeconds(30));

            var result = await client.ReadResourceAsync(resourceUri, cancellationToken: timeoutCts.Token)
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

        public async Task<McpAppToolExecutionResult> CallToolAsync(
            string toolName,
            JsonObject? arguments,
            CancellationToken cancellationToken = default)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(toolTimeout > TimeSpan.Zero ? toolTimeout : TimeSpan.FromSeconds(60));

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

            var callResult = await client.CallToolAsync(
                toolName,
                arguments: argDict,
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            var (node, isError) = McpAppToolWrapper.ConvertToolResultToJson(callResult);
            return new McpAppToolExecutionResult(node, isError);
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await client.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                if (inProcessServerHost is not null)
                {
                    try
                    {
                        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                        await inProcessServerHost.StopAsync(cts.Token).ConfigureAwait(false);
                    }
                    catch
                    {
                        // Best-effort cleanup on shutdown.
                    }

                    inProcessServerHost.Dispose();
                }
            }
        }
    }
}
