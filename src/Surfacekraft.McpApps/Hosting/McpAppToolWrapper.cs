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
        ILogger? logger = null)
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
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>Gets the normalized MCP Apps UI metadata associated with this tool.</summary>
    public McpAppToolMetadata ToolMetadata => _toolMetadata;

    /// <inheritdoc />
    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        // When no AG-UI MCP Apps sink is active (for example, CLI or non-UI host), fall back transparently.
        if (!McpAppEventContext.HasActiveSink)
        {
            return await base.InvokeCoreAsync(arguments, cancellationToken).ConfigureAwait(false);
        }

        string? appId = null;
        try
        {
            var resource = await _resourceLoader(_toolMetadata.ResourceUri, cancellationToken).ConfigureAwait(false);
            if (resource is not null)
            {
                var payloadIssues = McpAppCspBuilder.ValidateResourcePayload(resource.ResourceUri, resource.Html);
                if (!payloadIssues.Any(i => i.Severity == McpAppValidationSeverity.Error))
                {
                    appId = Guid.NewGuid().ToString("N")[..12];
                    var record = new McpAppInvocationRecord(
                        AppId: appId,
                        ServerId: _serverId,
                        ServerName: _serverName,
                        ToolName: _rawToolName,
                        Resource: resource,
                        CreatedAt: DateTimeOffset.UtcNow);
                    _registry.Register(record);

                    var toolInputJson = SerializeArgumentsToJsonObject(arguments);
                    McpAppEventContext.TryEmit(McpAppSurfaceEmitter.ActivitySnapshot(record, toolInputJson, _options));
                }
                else
                {
                    _logger.LogWarning(
                        "Skipping MCP App launch for tool {ToolName} ({ResourceUri}) due to validation error(s): {Errors}",
                        _rawToolName,
                        _toolMetadata.ResourceUri,
                        string.Join("; ", payloadIssues.Select(i => $"{i.Code}: {i.Message}")));
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Failed to load MCP App resource '{ResourceUri}' for tool '{ToolName}'; falling back to standard tool result.",
                _toolMetadata.ResourceUri,
                _rawToolName);
        }

        try
        {
            var result = await base.InvokeCoreAsync(arguments, cancellationToken).ConfigureAwait(false);
            if (appId is not null)
            {
                var (resultNode, isError) = ConvertToolResultToJson(result);
                McpAppEventContext.TryEmit(McpAppSurfaceEmitter.ToolResultDelta(appId, resultNode, isError));
            }

            return result;
        }
        catch (Exception ex)
        {
            if (appId is not null && ex is not OperationCanceledException)
            {
                McpAppEventContext.TryEmit(McpAppSurfaceEmitter.ToolResultDelta(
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
                    if (block is TextContentBlock textBlock)
                    {
                        contentArr.Add((JsonNode)new JsonObject
                        {
                            ["type"] = "text",
                            ["text"] = textBlock.Text,
                        });
                    }
                    else
                    {
                        contentArr.Add((JsonNode)new JsonObject
                        {
                            ["type"] = block.Type ?? "unknown",
                        });
                    }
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
