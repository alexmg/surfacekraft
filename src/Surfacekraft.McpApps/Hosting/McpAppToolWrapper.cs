using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace Surfacekraft.McpApps;

/// <summary>
/// <see cref="DelegatingAIFunction"/> that intercepts MCP tool calls declaring a <c>ui://</c> resource URI,
/// registers the active invocation in <see cref="IMcpAppHostRegistry"/>, emits ordered AG-UI
/// <c>mcp-app</c> <c>ACTIVITY_SNAPSHOT</c> and <c>ACTIVITY_DELTA</c> events via <see cref="McpAppEventContext"/>,
/// and returns the original tool result to the model untouched (preserving progressive fallback).
/// </summary>
public sealed class McpAppToolWrapper : DelegatingAIFunction
{
    private readonly string _serverId;
    private readonly string _serverName;
    private readonly string _rawToolName;
    private readonly McpAppToolMetadata _toolMetadata;
    private readonly Func<string, CancellationToken, Task<McpAppResourceSnapshot?>> _resourceLoader;
    private readonly IMcpAppHostRegistry _registry;
    private readonly McpAppHostOptions _options;
    private readonly IMcpAppSessionAccessor? _sessionAccessor;
    private readonly ILogger _logger;

    /// <summary>Initializes a new <see cref="McpAppToolWrapper"/> around <paramref name="innerFunction"/>.</summary>
    public McpAppToolWrapper(
        AIFunction innerFunction,
        string serverId,
        string serverName,
        string rawToolName,
        McpAppToolMetadata toolMetadata,
        Func<string, CancellationToken, Task<McpAppResourceSnapshot?>> resourceLoader,
        IMcpAppHostRegistry registry,
        McpAppHostOptions options,
        ILogger? logger = null,
        IMcpAppSessionAccessor? sessionAccessor = null)
        : base(innerFunction)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serverId);
        ArgumentException.ThrowIfNullOrWhiteSpace(serverName);
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToolName);
        ArgumentNullException.ThrowIfNull(toolMetadata);
        ArgumentNullException.ThrowIfNull(resourceLoader);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(options);

        _serverId = serverId;
        _serverName = serverName;
        _rawToolName = rawToolName;
        _toolMetadata = toolMetadata;
        _resourceLoader = resourceLoader;
        _registry = registry;
        _options = options;
        _sessionAccessor = sessionAccessor;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>Gets the owning MCP server identifier.</summary>
    public string ServerId => _serverId;

    /// <summary>Gets the human-readable owning MCP server name.</summary>
    public string ServerName => _serverName;

    /// <summary>Gets the raw MCP tool name on the owning server.</summary>
    public string RawToolName => _rawToolName;

    /// <summary>Gets the normalized MCP Apps UI metadata associated with this tool.</summary>
    public McpAppToolMetadata ToolMetadata => _toolMetadata;

    internal Task<McpAppResourceSnapshot?> LoadResourceAsync(CancellationToken cancellationToken) =>
        _resourceLoader(_toolMetadata.ResourceUri, cancellationToken);

    internal McpAppInvocationRecord RegisterInvocation(string appId, McpAppResourceSnapshot resource)
    {
        var record = new McpAppInvocationRecord(
            AppId: appId,
            ServerId: _serverId,
            ServerName: _serverName,
            ToolName: _rawToolName,
            Resource: resource,
            CreatedAt: DateTimeOffset.UtcNow,
            SessionKey: _sessionAccessor?.GetCurrentSessionKey());
        _registry.Register(record);
        return record;
    }

    /// <inheritdoc />
    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        // When no MCP Apps sink is active (for example, CLI or non-UI host), fall back transparently.
        if (!McpAppEventContext.HasActiveSink)
        {
            return await base.InvokeCoreAsync(arguments, cancellationToken).ConfigureAwait(false);
        }

        string? appId = null;
        var loadStopwatch = Stopwatch.StartNew();
        using (var loadActivity = McpAppDiagnostics.ActivitySource.StartActivity("mcp_apps.resource.load"))
        {
            loadActivity?.SetTag("mcp_apps.server", _serverId);
            loadActivity?.SetTag("mcp_apps.tool", _rawToolName);
            loadActivity?.SetTag("mcp_apps.resource_uri", _toolMetadata.ResourceUri);
            try
            {
                McpAppResourceSnapshot? resource;
                string? preflightAppId = null;
                var wasPrelaunched = false;
                var cacheHit = false;

                if (McpAppEventContext.TryDequeuePreflight(Name, out var candidateId, out var prefetchTask, out var prelaunched))
                {
                    preflightAppId = candidateId;
                    wasPrelaunched = prelaunched;
                    cacheHit = prefetchTask.IsCompletedSuccessfully;
                    resource = await prefetchTask.ConfigureAwait(false)
                        ?? await _resourceLoader(_toolMetadata.ResourceUri, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    resource = await _resourceLoader(_toolMetadata.ResourceUri, cancellationToken).ConfigureAwait(false);
                }

                if (resource is not null)
                {
                    var payloadIssues = McpAppCspBuilder.ValidateResourcePayload(resource.ResourceUri, resource.Html);
                    McpAppDiagnostics.RecordValidationIssues(payloadIssues);
                    McpAppDiagnostics.RecordValidationIssues(resource.Csp.Issues);

                    var inlineDelivery = Encoding.UTF8.GetByteCount(resource.Html) <= _options.InlineHtmlMaxBytes;
                    if (!payloadIssues.Any(i => i.Severity == McpAppValidationSeverity.Error))
                    {
                        appId = preflightAppId ?? GenerateOpaqueAppId();
                        var record = RegisterInvocation(appId, resource);

                        var toolInputJson = SerializeArgumentsToJsonObject(arguments);
                        McpAppEventContext.TryEmit(new McpAppLaunchContent(record, toolInputJson, _options, wasPrelaunched));
                        McpAppDiagnostics.RecordResourceLoad(_serverId, _rawToolName, cacheHit, inlineDelivery, succeeded: true, loadStopwatch.Elapsed.TotalMilliseconds);
                    }
                    else
                    {
                        McpAppDiagnostics.RecordResourceLoad(_serverId, _rawToolName, cacheHit, inlineDelivery, succeeded: false, loadStopwatch.Elapsed.TotalMilliseconds);
                        McpAppDiagnostics.ResourceValidationFailed(
                            _logger,
                            _rawToolName,
                            _toolMetadata.ResourceUri,
                            string.Join("; ", payloadIssues.Select(i => $"{i.Code}: {i.Message}")));
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                loadActivity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                McpAppDiagnostics.RecordResourceLoad(_serverId, _rawToolName, cacheHit: false, inlineDelivery: false, succeeded: false, loadStopwatch.Elapsed.TotalMilliseconds);
                McpAppDiagnostics.ResourceLoadFailed(_logger, ex, _toolMetadata.ResourceUri, _rawToolName);
            }
        }

        try
        {
            var result = await base.InvokeCoreAsync(arguments, cancellationToken).ConfigureAwait(false);
            if (appId is not null)
            {
                var (resultNode, isError) = ConvertToolResultToJson(result);
                McpAppEventContext.TryEmit(new McpAppResultContent(appId, resultNode, isError));
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            if (appId is not null)
            {
                McpAppEventContext.TryEmit(new McpAppResultContent(
                    appId,
                    new JsonObject { ["cancelled"] = true },
                    isError: true,
                    errorMessage: "Tool invocation was cancelled.",
                    isCancelled: true));
            }

            throw;
        }
        catch (Exception ex)
        {
            if (appId is not null)
            {
                McpAppEventContext.TryEmit(new McpAppResultContent(
                    appId,
                    new JsonObject { ["error"] = ex.Message },
                    isError: true,
                    errorMessage: ex.Message));
            }

            throw;
        }
    }

    internal static JsonObject SerializeArgumentsToJsonObject(AIFunctionArguments? arguments)
    {
        var obj = new JsonObject();
        if (arguments is null)
        {
            return obj;
        }

        foreach (var (key, value) in arguments)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            obj[key] = ConvertValueToJsonNode(value);
        }

        return obj;
    }

    /// <summary>
    /// Converts a tool execution result (including <see cref="CallToolResult"/>, <see cref="JsonElement"/>,
    /// <see cref="JsonNode"/>, or primitive values) into an AOT-safe MCP JSON payload and error flag.
    /// </summary>
    public static (JsonNode Node, bool IsError) ConvertToolResultToJson(object? result)
    {
        if (result is null)
        {
            return (new JsonObject(), false);
        }

        if (result is CallToolResult callToolResult)
        {
            var contentArr = new JsonArray();
            if (callToolResult.Content is { Count: > 0 } blocks)
            {
                foreach (var block in blocks)
                {
                    contentArr.Add((JsonNode)SerializeContentBlock(block));
                }
            }

            var payload = new JsonObject
            {
                ["content"] = contentArr,
                ["isError"] = callToolResult.IsError == true,
            };

            if (callToolResult.StructuredContent is { } structured)
            {
                payload["structuredContent"] = JsonNode.Parse(structured.GetRawText());
            }

            return (payload, callToolResult.IsError == true);
        }

        if (result is JsonElement je)
        {
            var node = JsonNode.Parse(je.GetRawText()) ?? new JsonObject();
            var isErr = je.ValueKind == JsonValueKind.Object &&
                        je.TryGetProperty("isError", out var errProp) &&
                        errProp.ValueKind == JsonValueKind.True;
            return (node, isErr);
        }

        if (result is JsonNode jn)
        {
            return (jn.DeepClone(), false);
        }

        if (result is string s)
        {
            return (new JsonObject
            {
                ["content"] = new JsonArray
                {
                    (JsonNode)new JsonObject
                    {
                        ["type"] = "text",
                        ["text"] = s,
                    },
                },
                ["isError"] = false,
            }, false);
        }

        return (new JsonObject
        {
            ["content"] = new JsonArray
            {
                (JsonNode)new JsonObject
                {
                    ["type"] = "text",
                    ["text"] = result.ToString() ?? string.Empty,
                },
            },
            ["isError"] = false,
        }, false);
    }

    private static JsonObject SerializeContentBlock(ContentBlock block) => block switch
    {
        TextContentBlock textBlock => new JsonObject
        {
            ["type"] = "text",
            ["text"] = textBlock.Text,
        },
        ImageContentBlock imageBlock => new JsonObject
        {
            ["type"] = "image",
            ["data"] = EncodeBase64Data(imageBlock.Data, imageBlock.DecodedData),
            ["mimeType"] = imageBlock.MimeType,
        },
        AudioContentBlock audioBlock => new JsonObject
        {
            ["type"] = "audio",
            ["data"] = EncodeBase64Data(audioBlock.Data, audioBlock.DecodedData),
            ["mimeType"] = audioBlock.MimeType,
        },
        EmbeddedResourceBlock embedded => SerializeEmbeddedResourceBlock(embedded),
        ResourceLinkBlock link => SerializeResourceLinkBlock(link),
        _ => new JsonObject
        {
            ["type"] = block.Type ?? "unknown",
        },
    };

    private static JsonObject SerializeEmbeddedResourceBlock(EmbeddedResourceBlock embedded)
    {
        var resourceObj = new JsonObject();
        if (embedded.Resource is TextResourceContents textRes)
        {
            resourceObj["uri"] = textRes.Uri;
            if (!string.IsNullOrWhiteSpace(textRes.MimeType))
            {
                resourceObj["mimeType"] = textRes.MimeType;
            }

            resourceObj["text"] = textRes.Text;
        }
        else if (embedded.Resource is BlobResourceContents blobRes)
        {
            resourceObj["uri"] = blobRes.Uri;
            if (!string.IsNullOrWhiteSpace(blobRes.MimeType))
            {
                resourceObj["mimeType"] = blobRes.MimeType;
            }

            resourceObj["blob"] = EncodeBase64Data(blobRes.Blob, blobRes.DecodedData);
        }

        return new JsonObject
        {
            ["type"] = "resource",
            ["resource"] = resourceObj,
        };
    }

    private static JsonObject SerializeResourceLinkBlock(ResourceLinkBlock link)
    {
        var obj = new JsonObject
        {
            ["type"] = "resource_link",
            ["uri"] = link.Uri,
            ["name"] = link.Name,
        };
        if (!string.IsNullOrWhiteSpace(link.Title)) obj["title"] = link.Title;
        if (!string.IsNullOrWhiteSpace(link.Description)) obj["description"] = link.Description;
        if (!string.IsNullOrWhiteSpace(link.MimeType)) obj["mimeType"] = link.MimeType;
        if (link.Size.HasValue) obj["size"] = link.Size.Value;
        return obj;
    }

    private static string EncodeBase64Data(ReadOnlyMemory<byte> base64Utf8, ReadOnlyMemory<byte> decodedBytes)
    {
        if (!base64Utf8.IsEmpty)
        {
            return Encoding.UTF8.GetString(base64Utf8.Span);
        }

        return !decodedBytes.IsEmpty
            ? Convert.ToBase64String(decodedBytes.Span)
            : string.Empty;
    }

    internal static string GenerateOpaqueAppId() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(16))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

    private static JsonNode? ConvertValueToJsonNode(object? value) => value switch
    {
        null => null,
        JsonNode jn => jn.DeepClone(),
        JsonElement je => JsonNode.Parse(je.GetRawText()),
        string s => JsonValue.Create(s),
        bool b => JsonValue.Create(b),
        int i => JsonValue.Create(i),
        long l => JsonValue.Create(l),
        double d => JsonValue.Create(d),
        float f => JsonValue.Create(f),
        decimal m => JsonValue.Create(m),
        IEnumerable<KeyValuePair<string, object?>> dict => ConvertDictionary(dict),
        IEnumerable<object?> list => ConvertList(list),
        _ => JsonValue.Create(value.ToString()),
    };

    private static JsonObject ConvertDictionary(IEnumerable<KeyValuePair<string, object?>> dict)
    {
        var obj = new JsonObject();
        foreach (var (k, v) in dict)
        {
            obj[k] = ConvertValueToJsonNode(v);
        }

        return obj;
    }

    private static JsonArray ConvertList(IEnumerable<object?> items)
    {
        var arr = new JsonArray();
        foreach (var item in items)
        {
            arr.Add(ConvertValueToJsonNode(item));
        }

        return arr;
    }
}
