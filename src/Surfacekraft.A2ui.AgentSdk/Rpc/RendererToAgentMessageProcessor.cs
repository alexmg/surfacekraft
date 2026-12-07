using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Rpc;

/// <summary>
/// Routes and validates A2UI v1.0 renderer-to-agent messages (<c>action</c>, <c>callAgentFunction</c>, <c>error</c>, and <c>rendererFunctionResponse</c>).
/// </summary>
public sealed class RendererToAgentMessageProcessor
{
    private static readonly HashSet<string> KnownEnvelopeKinds = new(StringComparer.Ordinal)
    {
        "action",
        "callAgentFunction",
        "error",
        "rendererFunctionResponse",
    };

    private readonly AgentFunctionRegistry _agentFunctions;
    private readonly RendererMessageAsyncHandler? _onAction;
    private readonly RendererMessageAsyncHandler? _onError;
    private readonly RendererMessageAsyncHandler? _onRendererFunctionResponse;

    /// <summary>
    /// Initializes a new <see cref="RendererToAgentMessageProcessor"/> with asynchronous message handlers.
    /// </summary>
    public RendererToAgentMessageProcessor(
        IEnumerable<A2uiCatalog> catalogs,
        RendererMessageAsyncHandler? onAction = null,
        RendererMessageAsyncHandler? onError = null,
        RendererMessageAsyncHandler? onRendererFunctionResponse = null)
    {
        _agentFunctions = new AgentFunctionRegistry(catalogs);
        _onAction = onAction;
        _onError = onError;
        _onRendererFunctionResponse = onRendererFunctionResponse;
    }

    /// <summary>
    /// Initializes a new <see cref="RendererToAgentMessageProcessor"/> with synchronous boolean-returning message handlers.
    /// </summary>
    public RendererToAgentMessageProcessor(
        IEnumerable<A2uiCatalog> catalogs,
        Func<JsonObject, bool>? onAction,
        Func<JsonObject, bool>? onError = null,
        Func<JsonObject, bool>? onRendererFunctionResponse = null)
        : this(
            catalogs,
            onAction is null ? null : (payload, _) => Task.FromResult(onAction(payload)),
            onError is null ? null : (payload, _) => Task.FromResult(onError(payload)),
            onRendererFunctionResponse is null ? null : (payload, _) => Task.FromResult(onRendererFunctionResponse(payload)))
    {
    }

    /// <summary>
    /// Initializes a new <see cref="RendererToAgentMessageProcessor"/> with synchronous void message handlers.
    /// </summary>
    public RendererToAgentMessageProcessor(
        IEnumerable<A2uiCatalog> catalogs,
        Action<JsonObject>? onAction,
        Action<JsonObject>? onError = null,
        Action<JsonObject>? onRendererFunctionResponse = null)
        : this(
            catalogs,
            onAction is null ? null : (payload, _) => { onAction(payload); return Task.FromResult(true); },
            onError is null ? null : (payload, _) => { onError(payload); return Task.FromResult(true); },
            onRendererFunctionResponse is null ? null : (payload, _) => { onRendererFunctionResponse(payload); return Task.FromResult(true); })
    {
    }

    /// <summary>Gets the registered v1.0 catalogs handled by this processor.</summary>
    public IReadOnlyList<A2uiCatalog> Catalogs => _agentFunctions.Catalogs;

    /// <summary>
    /// Validates and dispatches a renderer-to-agent message object and returns any generated replies.
    /// </summary>
    public async Task<ProcessResult> ProcessAsync(
        JsonNode? messageNode,
        CancellationToken cancellationToken = default)
    {
        if (messageNode is not JsonObject message)
        {
            throw new A2uiValidationError(
                $"Renderer-to-agent message must be a JSON object, got {messageNode?.GetType().Name ?? "null"}.");
        }

        var kind = ReadEnvelopeKind(message);
        if (kind == "callAgentFunction")
        {
            var reply = await _agentFunctions.HandleAsync(message, cancellationToken).ConfigureAwait(false);
            return new ProcessResult(Handled: true, Replies: [reply]);
        }

        var handler = kind switch
        {
            "action" => _onAction,
            "error" => _onError,
            "rendererFunctionResponse" => _onRendererFunctionResponse,
            _ => null,
        };

        if (handler is null)
        {
            return new ProcessResult(Handled: false, Replies: []);
        }

        ValidateEnvelopeBody(kind, message[kind]);
        var body = (JsonObject)message[kind]!;
        var handled = await handler(body, cancellationToken).ConfigureAwait(false);
        return new ProcessResult(Handled: handled, Replies: []);
    }

    private static string ReadEnvelopeKind(JsonObject message)
    {
        var version = message["version"] is JsonValue vv && vv.TryGetValue<string>(out var vs) ? vs : null;
        if (version != A2uiConstants.Version10)
        {
            var formattedVersion = version is null ? "null" : JsonValue.Create(version)!.ToJsonString();
            throw new A2uiValidationError(
                $"Renderer-to-agent message requires protocol version '1.0', got {formattedVersion}.");
        }

        var otherKeys = message
            .Select(kv => kv.Key)
            .Where(k => k != "version")
            .ToList();
        if (otherKeys.Count != 1 || !KnownEnvelopeKinds.Contains(otherKeys[0]))
        {
            throw new A2uiValidationError(
                "Renderer-to-agent message must contain 'version' and one of 'action', 'callAgentFunction', 'error', or 'rendererFunctionResponse'.");
        }

        return otherKeys[0];
    }

    private static void ValidateEnvelopeBody(string kind, JsonNode? bodyNode)
    {
        if (bodyNode is not JsonObject body)
        {
            throw new A2uiValidationError($"'{kind}' must be a JSON object.");
        }

        switch (kind)
        {
            case "action":
                ValidateActionBody(body);
                break;
            case "error":
                ValidateErrorBody(body);
                break;
            case "rendererFunctionResponse":
                ValidateRendererFunctionResponseBody(body);
                break;
        }
    }

    private static void ValidateActionBody(JsonObject body)
    {
        foreach (var req in new[] { "name", "surfaceId", "sourceComponentId", "timestamp", "context" })
        {
            if (!body.ContainsKey(req))
            {
                throw new A2uiValidationError($"action missing required property '{req}'.");
            }
        }

        foreach (var kv in body)
        {
            if (kv.Key is not ("name" or "surfaceId" or "sourceComponentId" or "timestamp" or "context"))
            {
                throw new A2uiValidationError($"action has unexpected property '{kv.Key}'.");
            }
        }

        if (body["name"] is not JsonValue nv || !nv.TryGetValue<string>(out _))
        {
            throw new A2uiValidationError("action 'name' must be a string.");
        }

        if (body["surfaceId"] is not JsonValue sv || !sv.TryGetValue<string>(out _))
        {
            throw new A2uiValidationError("action 'surfaceId' must be a string.");
        }

        if (body["sourceComponentId"] is not JsonValue scv || !scv.TryGetValue<string>(out var srcId) || !Uax31.IsValidIdentifier(srcId))
        {
            throw new A2uiValidationError("action 'sourceComponentId' must be a valid UAX #31 identifier string.");
        }

        if (body["timestamp"] is not JsonValue tv || !tv.TryGetValue<string>(out _))
        {
            throw new A2uiValidationError("action 'timestamp' must be an ISO 8601 string.");
        }

        if (body["context"] is not JsonObject)
        {
            throw new A2uiValidationError("action 'context' must be a JSON object.");
        }
    }

    private static void ValidateErrorBody(JsonObject body)
    {
        foreach (var req in new[] { "code", "surfaceId", "message" })
        {
            if (!body.ContainsKey(req))
            {
                throw new A2uiValidationError($"error missing required property '{req}'.");
            }
        }

        if (body["code"] is not JsonValue cv || !cv.TryGetValue<string>(out var code))
        {
            throw new A2uiValidationError("error 'code' must be a string.");
        }

        if (body["surfaceId"] is not JsonValue sv || !sv.TryGetValue<string>(out _))
        {
            throw new A2uiValidationError("error 'surfaceId' must be a string.");
        }

        if (body["message"] is not JsonValue mv || !mv.TryGetValue<string>(out _))
        {
            throw new A2uiValidationError("error 'message' must be a string.");
        }

        if (code == "VALIDATION_FAILED")
        {
            if (body["path"] is not JsonValue pv || !pv.TryGetValue<string>(out _))
            {
                throw new A2uiValidationError("VALIDATION_FAILED error requires a string 'path'.");
            }

            if (body.Any(kv => kv.Key is not ("code" or "surfaceId" or "path" or "message")))
            {
                throw new A2uiValidationError("VALIDATION_FAILED error has unexpected properties.");
            }
        }
    }

    private static void ValidateRendererFunctionResponseBody(JsonObject body)
    {
        if (body["functionCallId"] is not JsonValue cidVal ||
            !cidVal.TryGetValue<string>(out var callId) ||
            string.IsNullOrEmpty(callId))
        {
            throw new A2uiValidationError("rendererFunctionResponse requires a non-empty string 'functionCallId'.");
        }

        foreach (var kv in body)
        {
            if (kv.Key is not ("functionCallId" or "value" or "error"))
            {
                throw new A2uiValidationError($"rendererFunctionResponse has unexpected property '{kv.Key}'.");
            }
        }

        var hasValue = body.ContainsKey("value");
        var hasError = body.ContainsKey("error");
        if (hasValue == hasError)
        {
            throw new A2uiValidationError(
                "rendererFunctionResponse must contain exactly one of 'value' or 'error'.");
        }

        if (hasError)
        {
            if (body["error"] is not JsonObject errObj)
            {
                throw new A2uiValidationError("rendererFunctionResponse 'error' must be a JSON object.");
            }

            if (errObj["code"] is not JsonValue ecv || !ecv.TryGetValue<string>(out var errCode) || string.IsNullOrEmpty(errCode))
            {
                throw new A2uiValidationError("rendererFunctionResponse error requires a non-empty string 'code'.");
            }

            if (errObj["message"] is not JsonValue emv || !emv.TryGetValue<string>(out _))
            {
                throw new A2uiValidationError("rendererFunctionResponse error requires a string 'message'.");
            }

            if (errObj.Any(kv => kv.Key is not ("code" or "message")))
            {
                throw new A2uiValidationError("rendererFunctionResponse error can only contain 'code' and 'message'.");
            }
        }
    }
}
