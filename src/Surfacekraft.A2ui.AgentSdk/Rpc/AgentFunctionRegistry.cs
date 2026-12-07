using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Rpc;

internal sealed class AgentFunctionRegistry
{
    private readonly List<A2uiCatalog> _catalogs = [];
    private readonly Dictionary<string, (A2uiCatalog Catalog, AgentFunction Function)> _uniqueFunctions = new(StringComparer.Ordinal);
    private readonly HashSet<string> _ambiguousNames = new(StringComparer.Ordinal);

    public AgentFunctionRegistry(IEnumerable<A2uiCatalog> catalogs)
    {
        ArgumentNullException.ThrowIfNull(catalogs);

        foreach (var catalog in catalogs)
        {
            if (catalog.Version != A2uiVersion.V10)
            {
                throw new A2uiCatalogError(
                    $"Catalog '{catalog.CatalogId}' targets protocol version {catalog.ProtocolVersion}, but agent functions need v1.0 or later.");
            }

            if (_catalogs.Any(c => c.CatalogId == catalog.CatalogId))
            {
                throw new A2uiCatalogError(
                    $"Catalog '{catalog.CatalogId}' is listed more than once.");
            }

            _catalogs.Add(catalog);
        }

        foreach (var catalog in _catalogs)
        {
            foreach (var (name, fn) in catalog.AgentFunctions)
            {
                if (_ambiguousNames.Contains(name))
                {
                    continue;
                }

                if (_uniqueFunctions.ContainsKey(name))
                {
                    _uniqueFunctions.Remove(name);
                    _ambiguousNames.Add(name);
                    continue;
                }

                _uniqueFunctions[name] = (catalog, fn);
            }
        }
    }

    public IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;

    public async Task<JsonObject> HandleAsync(
        JsonObject message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var (callId, callOrError) = ReadEnvelope(message);
        if (callOrError is JsonObject errResponse)
        {
            return errResponse;
        }

        var (surfaceId, call) = ((string, JsonObject))callOrError!;
        var resolved = ResolveCall(callId, call);
        if (resolved is JsonObject resolveErrResponse)
        {
            return resolveErrResponse;
        }

        var (catalog, fn, fnName, rawArgs) = ((A2uiCatalog, AgentFunction, string, JsonObject))resolved!;

        JsonObject args;
        try
        {
            var validator = new PayloadValidator(catalog, ValidationConfig.Strict);
            args = validator.ValidateFunction(fnName, rawArgs);
        }
        catch (A2uiValidationError ex)
        {
            return ErrorResponse(callId, RpcErrorCodes.InvalidFunctionCall, ex.Message);
        }

        var context = new AgentFunctionContext(
            CatalogId: catalog.CatalogId,
            SurfaceId: surfaceId,
            FunctionCallId: callId);

        JsonNode? value;
        try
        {
            value = await fn.InvokeAsync(args, context, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (A2uiRpcError ex)
        {
            var errCode = string.IsNullOrEmpty(ex.Code) ? RpcErrorCodes.ExecutionError : ex.Code;
            var errMsg = string.IsNullOrEmpty(ex.Message) ? ex.GetType().Name : ex.Message;
            return ErrorResponse(callId, errCode, errMsg);
        }
        catch (Exception ex)
        {
            var errMsg = string.IsNullOrEmpty(ex.Message) ? ex.GetType().Name : ex.Message;
            return ErrorResponse(callId, RpcErrorCodes.ExecutionError, errMsg);
        }

        try
        {
            CheckReturnValue(fn, value);
        }
        catch (A2uiValidationError ex)
        {
            return ErrorResponse(callId, RpcErrorCodes.ExecutionError, ex.Message);
        }

        return ValueResponse(callId, value);
    }

    private static (string CallId, object CallOrError) ReadEnvelope(JsonObject message)
    {
        if (message["callAgentFunction"] is not JsonObject body)
        {
            throw new A2uiValidationError("Message has no 'callAgentFunction' object.");
        }

        var version = message["version"] is JsonValue vv && vv.TryGetValue<string>(out var vs) ? vs : null;
        if (version != A2uiConstants.Version10)
        {
            var formattedVersion = version is null ? "null" : JsonValue.Create(version)!.ToJsonString();
            throw new A2uiValidationError(
                $"callAgentFunction requires protocol version '1.0', got {formattedVersion}.");
        }

        if (message.Any(kv => kv.Key is not ("version" or "callAgentFunction")))
        {
            throw new A2uiValidationError(
                "A callAgentFunction message can only have 'version' and 'callAgentFunction'.");
        }

        var callId = body["functionCallId"] is JsonValue cidVal && cidVal.TryGetValue<string>(out var cids)
            ? cids
            : null;
        if (string.IsNullOrEmpty(callId))
        {
            throw new A2uiValidationError("callAgentFunction needs a non-empty 'functionCallId'.");
        }

        if (body.Any(kv => kv.Key is not ("surfaceId" or "functionCallId" or "callFunction")))
        {
            return (
                callId,
                ErrorResponse(
                    callId,
                    RpcErrorCodes.InvalidFunctionCall,
                    "callAgentFunction has unexpected properties."));
        }

        var surfaceId = body["surfaceId"] is JsonValue sidVal && sidVal.TryGetValue<string>(out var sids)
            ? sids
            : null;
        if (string.IsNullOrEmpty(surfaceId))
        {
            return (
                callId,
                ErrorResponse(
                    callId,
                    RpcErrorCodes.InvalidFunctionCall,
                    "callAgentFunction needs a non-empty 'surfaceId'."));
        }

        if (body["callFunction"] is not JsonObject call)
        {
            return (
                callId,
                ErrorResponse(
                    callId,
                    RpcErrorCodes.InvalidFunctionCall,
                    "callAgentFunction needs a 'callFunction' object."));
        }

        return (callId, (surfaceId, call));
    }

    private object ResolveCall(string callId, JsonObject call)
    {
        if (call.Any(kv => kv.Key is not ("@call" or "args" or "catalogId")))
        {
            return ErrorResponse(
                callId,
                RpcErrorCodes.InvalidFunctionCall,
                "callFunction can only have '@call', 'args', and 'catalogId'.");
        }

        var fnName = call["@call"] is JsonValue fnVal && fnVal.TryGetValue<string>(out var fns)
            ? fns
            : null;
        if (string.IsNullOrEmpty(fnName))
        {
            return ErrorResponse(
                callId,
                RpcErrorCodes.InvalidFunctionCall,
                "callFunction needs a non-empty '@call' function name.");
        }

        call.TryGetPropertyValue("args", out var rawArgsNode);
        JsonObject rawArgs;
        if (rawArgsNode is null)
        {
            rawArgs = new JsonObject();
        }
        else if (rawArgsNode is JsonObject argsObj)
        {
            rawArgs = argsObj;
        }
        else
        {
            return ErrorResponse(
                callId,
                RpcErrorCodes.InvalidFunctionCall,
                "callFunction 'args' must be an object when present.");
        }

        string? catalogId = null;
        if (call.TryGetPropertyValue("catalogId", out var catIdNode) && catIdNode is not null)
        {
            if (catIdNode is not JsonValue catVal ||
                !catVal.TryGetValue<string>(out catalogId))
            {
                return ErrorResponse(
                    callId,
                    RpcErrorCodes.InvalidFunctionCall,
                    "callFunction 'catalogId' must be a string when present.");
            }
        }

        A2uiCatalog catalog;
        AgentFunction fn;
        if (catalogId is not null)
        {
            var matchedCat = _catalogs.FirstOrDefault(c => c.CatalogId == catalogId);
            if (matchedCat is null)
            {
                return ErrorResponse(
                    callId,
                    RpcErrorCodes.UnknownFunction,
                    $"No catalog '{catalogId}' is registered.");
            }

            if (!matchedCat.AgentFunctions.TryGetValue(fnName, out var matchedFn))
            {
                return ErrorResponse(
                    callId,
                    RpcErrorCodes.UnknownFunction,
                    $"Catalog '{catalogId}' has no agent function '{fnName}'.");
            }

            catalog = matchedCat;
            fn = matchedFn;
        }
        else
        {
            if (_ambiguousNames.Contains(fnName))
            {
                return ErrorResponse(
                    callId,
                    RpcErrorCodes.InvalidFunctionCall,
                    $"Agent function '{fnName}' is in more than one catalog; pass 'catalogId'.");
            }

            if (!_uniqueFunctions.TryGetValue(fnName, out var uniqueEntry))
            {
                return ErrorResponse(
                    callId,
                    RpcErrorCodes.UnknownFunction,
                    $"No agent function named '{fnName}' is registered.");
            }

            (catalog, fn) = uniqueEntry;
        }

        if (fn.AllowedCallers == "agentOnly")
        {
            return ErrorResponse(
                callId,
                RpcErrorCodes.InvalidFunctionCall,
                $"Function '{fnName}' can't be called by the renderer (allowedCallers is agentOnly).");
        }

        return (catalog, fn, fnName, rawArgs);
    }

    private static void CheckReturnValue(AgentFunction fn, JsonNode? value)
    {
        EnsureValidJsonValue(fn.Name, value);
        var returnType = fn.ReturnType;
        if (value is null || returnType is "any" or "void")
        {
            return;
        }

        var matches = returnType switch
        {
            "string" => value is JsonValue v && v.GetValueKind() == JsonValueKind.String,
            "number" => value is JsonValue v && v.GetValueKind() == JsonValueKind.Number,
            "boolean" => value is JsonValue v && v.GetValueKind() is JsonValueKind.True or JsonValueKind.False,
            "array" => value is JsonArray,
            "object" => value is JsonObject,
            _ => false,
        };

        if (!matches)
        {
            throw new A2uiValidationError(
                $"Agent function '{fn.Name}' declares returnType '{returnType}', but returned {value?.GetType().Name ?? "null"}.");
        }
    }

    private static void EnsureValidJsonValue(string fnName, JsonNode? value)
    {
        switch (value)
        {
            case null:
                return;
            case JsonValue val:
                if (val.GetValueKind() == JsonValueKind.Number &&
                    val.TryGetValue<double>(out var d) &&
                    (double.IsNaN(d) || double.IsInfinity(d)))
                {
                    throw new A2uiValidationError(
                        $"Agent function '{fnName}' returned a value that can't be serialized to JSON: non-finite number.");
                }

                return;
            case JsonArray arr:
                foreach (var item in arr)
                {
                    EnsureValidJsonValue(fnName, item);
                }

                return;
            case JsonObject obj:
                foreach (var kv in obj)
                {
                    EnsureValidJsonValue(fnName, kv.Value);
                }

                return;
        }
    }

    private static JsonObject ValueResponse(string callId, JsonNode? value) =>
        new()
        {
            ["version"] = A2uiConstants.Version10,
            ["agentFunctionResponse"] = new JsonObject
            {
                ["functionCallId"] = callId,
                ["value"] = value?.DeepClone(),
            },
        };

    private static JsonObject ErrorResponse(string callId, string code, string message) =>
        new()
        {
            ["version"] = A2uiConstants.Version10,
            ["agentFunctionResponse"] = new JsonObject
            {
                ["functionCallId"] = callId,
                ["error"] = new JsonObject
                {
                    ["code"] = code,
                    ["message"] = message,
                },
            },
        };
}
