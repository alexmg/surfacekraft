using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Rpc;

/// <summary>
/// Manages agent-initiated RPC calls to renderer-side functions in A2UI v1.0, tracking pending calls, timeouts, and responses.
/// </summary>
public sealed class RendererFunctionCalls : IDisposable
{
    private const int DefaultMaxPending = 100;
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    private readonly OutboundMessageAsyncSender _send;
    private readonly Dictionary<string, A2uiCatalog>? _catalogs;
    private readonly TimeSpan _defaultTimeout;
    private readonly int _maxPending;
    private readonly bool _enableRealTimeouts;
    private readonly Dictionary<string, PendingCall> _pending = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private bool _disposed;
    private long _virtualNowMs;

    /// <summary>
    /// Initializes a new <see cref="RendererFunctionCalls"/> coordinator using an asynchronous message sender.
    /// </summary>
    public RendererFunctionCalls(
        OutboundMessageAsyncSender send,
        IEnumerable<A2uiCatalog>? catalogs = null,
        TimeSpan? defaultTimeout = null,
        int maxPending = DefaultMaxPending)
        : this(send, catalogs, defaultTimeout, maxPending, enableRealTimeouts: true)
    {
    }

    internal RendererFunctionCalls(
        OutboundMessageAsyncSender send,
        IEnumerable<A2uiCatalog>? catalogs,
        TimeSpan? defaultTimeout,
        int maxPending,
        bool enableRealTimeouts)
    {
        _send = send ?? throw new ArgumentNullException(nameof(send));
        var timeout = defaultTimeout ?? DefaultTimeout;
        ValidatePositiveTimeout(timeout, nameof(defaultTimeout));

        if (maxPending <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxPending),
                $"maxPending must be a positive integer, got {maxPending}.");
        }

        _defaultTimeout = timeout;
        _maxPending = maxPending;
        _enableRealTimeouts = enableRealTimeouts;

        if (catalogs is not null)
        {
            _catalogs = new Dictionary<string, A2uiCatalog>(StringComparer.Ordinal);
            foreach (var catalog in catalogs)
            {
                if (catalog.Version != A2uiVersion.V10)
                {
                    throw new A2uiCatalogError(
                        $"Catalog '{catalog.CatalogId}' targets protocol version {catalog.ProtocolVersion}, but renderer function calls need v1.0 or later.");
                }

                if (!_catalogs.TryAdd(catalog.CatalogId, catalog))
                {
                    throw new A2uiCatalogError(
                        $"Catalog '{catalog.CatalogId}' is listed more than once.");
                }
            }
        }
    }

    /// <summary>
    /// Initializes a new <see cref="RendererFunctionCalls"/> coordinator using a synchronous send callback.
    /// </summary>
    public RendererFunctionCalls(
        Action<JsonObject> send,
        IEnumerable<A2uiCatalog>? catalogs = null,
        TimeSpan? defaultTimeout = null,
        int maxPending = DefaultMaxPending)
        : this(
            (msg, _) =>
            {
                ArgumentNullException.ThrowIfNull(send);
                send(msg);
                return Task.CompletedTask;
            },
            catalogs,
            defaultTimeout,
            maxPending)
    {
        ArgumentNullException.ThrowIfNull(send);
    }

    /// <summary>
    /// Initializes a new <see cref="RendererFunctionCalls"/> coordinator using a task-returning send callback.
    /// </summary>
    public RendererFunctionCalls(
        Func<JsonObject, Task> send,
        IEnumerable<A2uiCatalog>? catalogs = null,
        TimeSpan? defaultTimeout = null,
        int maxPending = DefaultMaxPending)
        : this(
            (msg, _) =>
            {
                ArgumentNullException.ThrowIfNull(send);
                return send(msg);
            },
            catalogs,
            defaultTimeout,
            maxPending)
    {
        ArgumentNullException.ThrowIfNull(send);
    }

    /// <summary>Gets the optional list of v1.0 catalogs used to validate outbound calls.</summary>
    public IReadOnlyList<A2uiCatalog>? Catalogs =>
        _catalogs?.Values.ToList();

    /// <summary>Gets the number of currently in-flight renderer function calls.</summary>
    public int PendingCount
    {
        get
        {
            lock (_gate)
            {
                return _pending.Count;
            }
        }
    }

    /// <summary>Gets a value indicating whether this instance has been disposed.</summary>
    public bool IsDisposed
    {
        get
        {
            lock (_gate)
            {
                return _disposed;
            }
        }
    }

    /// <summary>Returns <c>true</c> if a call with <paramref name="functionCallId"/> is currently awaiting a response.</summary>
    public bool IsPending(string functionCallId)
    {
        lock (_gate)
        {
            return _pending.ContainsKey(functionCallId);
        }
    }

    /// <summary>
    /// Dispatches an agent-initiated <c>callRendererFunction</c> message and awaits the renderer response.
    /// </summary>
    public async Task<JsonNode?> CallAsync(
        string name,
        string catalogId,
        JsonNode? args = null,
        TimeSpan? timeout = null,
        string? functionCallId = null,
        string? surfaceId = null,
        CancellationToken cancellationToken = default)
    {
        if (timeout.HasValue)
        {
            ValidatePositiveTimeout(timeout.Value, nameof(timeout));
        }

        var effectiveTimeout = timeout ?? _defaultTimeout;

        lock (_gate)
        {
            if (_disposed)
            {
                throw new A2uiRpcError(
                    RpcErrorCodes.Disposed,
                    "RendererFunctionCalls has been disposed.");
            }
        }

        string callId;
        if (functionCallId is null)
        {
            callId = $"call_{Guid.NewGuid():N}";
        }
        else if (string.IsNullOrEmpty(functionCallId))
        {
            throw new A2uiRpcError(
                RpcErrorCodes.InvalidFunctionCall,
                "functionCallId must be a non-empty string when given.");
        }
        else
        {
            callId = functionCallId;
        }

        lock (_gate)
        {
            if (_pending.ContainsKey(callId))
            {
                throw new A2uiRpcError(
                    RpcErrorCodes.Duplicate,
                    $"A renderer function call with functionCallId '{callId}' is already pending.",
                    functionCallId: callId);
            }

            if (_pending.Count >= _maxPending)
            {
                throw new A2uiRpcError(
                    RpcErrorCodes.TooManyPending,
                    $"RendererFunctionCalls already has {_maxPending} pending calls.",
                    functionCallId: callId);
            }
        }

        var normalizedArgs = CheckCall(name, catalogId, args, callId);
        var message = BuildCallMessage(callId, name, catalogId, normalizedArgs, surfaceId);

        var tcs = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously);
        PendingCall pendingCall;
        lock (_gate)
        {
            if (_disposed)
            {
                throw new A2uiRpcError(
                    RpcErrorCodes.Disposed,
                    "RendererFunctionCalls has been disposed.");
            }

            if (_pending.ContainsKey(callId))
            {
                throw new A2uiRpcError(
                    RpcErrorCodes.Duplicate,
                    $"A renderer function call with functionCallId '{callId}' is already pending.",
                    functionCallId: callId);
            }

            if (_pending.Count >= _maxPending)
            {
                throw new A2uiRpcError(
                    RpcErrorCodes.TooManyPending,
                    $"RendererFunctionCalls already has {_maxPending} pending calls.",
                    functionCallId: callId);
            }

            var deadlineMs = _virtualNowMs + (long)Math.Ceiling(effectiveTimeout.TotalMilliseconds);
            var timer = _enableRealTimeouts
                ? new Timer(OnRealTimerExpired, callId, effectiveTimeout, Timeout.InfiniteTimeSpan)
                : null;
            pendingCall = new PendingCall(callId, tcs, deadlineMs, effectiveTimeout, timer);
            _pending[callId] = pendingCall;
        }

        using var reg = cancellationToken.Register(() =>
        {
            PendingCall? removed = null;
            lock (_gate)
            {
                if (_pending.Remove(callId, out removed))
                {
                    removed.Timer?.Dispose();
                }
            }

            removed?.Completion.TrySetCanceled(cancellationToken);
        });

        try
        {
            await _send(message, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            lock (_gate)
            {
                if (_pending.Remove(callId, out var removed))
                {
                    removed.Timer?.Dispose();
                }
            }

            throw;
        }

        return await tcs.Task.ConfigureAwait(false);
    }

    /// <summary>
    /// Completes a pending call from a <c>rendererFunctionResponse</c> message; returns <c>true</c> if a matching pending call existed.
    /// </summary>
    public bool HandleResponse(JsonNode? responseNode)
    {
        if (responseNode is not JsonObject response)
        {
            throw new A2uiValidationError(
                $"rendererFunctionResponse must be a JSON object, got {responseNode?.GetType().Name ?? "null"}.");
        }

        var body = UnwrapResponse(response);
        var callId = body["functionCallId"]!.GetValue<string>();

        PendingCall? pending;
        lock (_gate)
        {
            if (!_pending.Remove(callId, out pending))
            {
                return false;
            }

            pending.Timer?.Dispose();
        }

        if (body["error"] is JsonObject errObj)
        {
            var code = errObj["code"]!.GetValue<string>();
            var msg = errObj["message"]!.GetValue<string>();
            pending.Completion.TrySetException(new A2uiRpcError(
                message: msg,
                code: code,
                functionCallId: callId));
        }
        else
        {
            pending.Completion.TrySetResult(body["value"]?.DeepClone());
        }

        return true;
    }

    /// <summary>
    /// Advances deterministic virtual time by <paramref name="duration"/> and times out any expired pending calls.
    /// </summary>
    public void AdvanceVirtualTime(TimeSpan duration)
    {
        var expired = new List<PendingCall>();
        lock (_gate)
        {
            _virtualNowMs += (long)Math.Round(duration.TotalMilliseconds);
            foreach (var kv in _pending.ToList())
            {
                if (_virtualNowMs >= kv.Value.DeadlineMs)
                {
                    _pending.Remove(kv.Key);
                    kv.Value.Timer?.Dispose();
                    expired.Add(kv.Value);
                }
            }
        }

        foreach (var call in expired)
        {
            call.Completion.TrySetException(new A2uiRpcError(
                message: $"Renderer function call '{call.CallId}' timed out after {call.Timeout.TotalSeconds:0.###}s.",
                code: RpcErrorCodes.Timeout,
                functionCallId: call.CallId));
        }
    }

    /// <inheritdoc />
    public void Dispose() => Dispose(null);

    /// <summary>
    /// Disposes this coordinator and cancels all pending calls with an optional <paramref name="reason"/>.
    /// </summary>
    public void Dispose(string? reason)
    {
        List<PendingCall> remaining;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            remaining = _pending.Values.ToList();
            _pending.Clear();
            foreach (var call in remaining)
            {
                call.Timer?.Dispose();
            }
        }

        var message = reason ?? "RendererFunctionCalls was disposed while waiting for a response.";
        foreach (var call in remaining)
        {
            call.Completion.TrySetException(new A2uiRpcError(
                message: message,
                code: RpcErrorCodes.Cancelled,
                functionCallId: call.CallId));
        }
    }

    private void OnRealTimerExpired(object? state)
    {
        if (state is not string callId)
        {
            return;
        }

        PendingCall? expired;
        lock (_gate)
        {
            if (!_pending.Remove(callId, out expired))
            {
                return;
            }

            expired.Timer?.Dispose();
        }

        expired.Completion.TrySetException(new A2uiRpcError(
            RpcErrorCodes.Timeout,
            $"Renderer function call '{callId}' timed out after {expired.Timeout.TotalSeconds:0.###}s.",
            functionCallId: callId));
    }

    private JsonObject CheckCall(string? name, string? catalogId, JsonNode? args, string callId)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new A2uiRpcError(
                RpcErrorCodes.InvalidFunctionCall,
                "The call needs a function name.",
                functionCallId: callId);
        }

        if (string.IsNullOrEmpty(catalogId))
        {
            throw new A2uiRpcError(
                RpcErrorCodes.InvalidFunctionCall,
                "Every agent-initiated renderer function call must declare a non-empty 'catalogId'.",
                functionCallId: callId);
        }

        if (PayloadValidator.IsSystemFunctionName(name) || !Uax31.IsValidIdentifier(name))
        {
            throw new A2uiRpcError(
                RpcErrorCodes.InvalidFunctionCall,
                $"Function name '{name}' must be a valid UAX #31 identifier.",
                functionCallId: callId);
        }

        JsonObject normalizedArgs;
        if (args is null)
        {
            normalizedArgs = new JsonObject();
        }
        else if (args is JsonObject argsObj)
        {
            foreach (var kv in argsObj)
            {
                if (!Uax31.IsValidIdentifier(kv.Key))
                {
                    throw new A2uiRpcError(
                        RpcErrorCodes.InvalidFunctionCall,
                        $"Function argument '{kv.Key}' in function '{name}' must be a valid UAX #31 identifier.",
                        functionCallId: callId);
                }

                CheckJsonValue(name, callId, kv.Value);
            }

            normalizedArgs = (JsonObject)argsObj.DeepClone();
        }
        else
        {
            throw new A2uiRpcError(
                RpcErrorCodes.InvalidFunctionCall,
                $"Function arguments for '{name}' must be an object/dictionary.",
                functionCallId: callId);
        }

        if (_catalogs is null)
        {
            return normalizedArgs;
        }

        if (!_catalogs.TryGetValue(catalogId, out var catalog))
        {
            throw new A2uiRpcError(
                RpcErrorCodes.UnknownFunction,
                $"No catalog '{catalogId}' is registered.",
                functionCallId: callId);
        }

        if (!catalog.RendererFunctions.TryGetValue(name, out var fn))
        {
            throw new A2uiRpcError(
                RpcErrorCodes.UnknownFunction,
                $"Catalog '{catalogId}' has no renderer function '{name}'.",
                functionCallId: callId);
        }

        if (fn.AllowedCallers is not ("agentOnly" or "rendererOrAgent"))
        {
            throw new A2uiRpcError(
                RpcErrorCodes.InvalidFunctionCall,
                $"Function '{name}' cannot be called by the agent (allowedCallers is {fn.AllowedCallers ?? "rendererOnly"}).",
                functionCallId: callId);
        }

        if (fn.RequiresUserActivation)
        {
            throw new A2uiRpcError(
                RpcErrorCodes.InvalidFunctionCall,
                $"Function '{name}' requires user activation and cannot be called by the agent.",
                functionCallId: callId);
        }

        try
        {
            var validator = new PayloadValidator(catalog, ValidationConfig.Strict);
            return validator.ValidateFunction(name, normalizedArgs);
        }
        catch (A2uiValidationError ex)
        {
            throw new A2uiRpcError(
                RpcErrorCodes.InvalidArguments,
                ex.Message,
                functionCallId: callId,
                innerException: ex);
        }
    }

    private static void CheckJsonValue(string fnName, string callId, JsonNode? value)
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
                    throw new A2uiRpcError(
                        RpcErrorCodes.InvalidFunctionCall,
                        $"Function arguments for '{fnName}' cannot be serialized to JSON: non-finite number.",
                        functionCallId: callId);
                }

                return;
            case JsonArray arr:
                foreach (var item in arr)
                {
                    CheckJsonValue(fnName, callId, item);
                }

                return;
            case JsonObject obj:
                foreach (var kv in obj)
                {
                    CheckJsonValue(fnName, callId, kv.Value);
                }

                return;
        }
    }

    private static JsonObject BuildCallMessage(
        string callId,
        string name,
        string catalogId,
        JsonObject args,
        string? surfaceId)
    {
        var callFunction = new JsonObject
        {
            ["@call"] = name,
            ["catalogId"] = catalogId,
            ["args"] = (JsonObject)args.DeepClone(),
        };

        var body = new JsonObject();
        if (!string.IsNullOrEmpty(surfaceId))
        {
            body["surfaceId"] = surfaceId;
        }

        body["functionCallId"] = callId;
        body["callFunction"] = callFunction;

        return new JsonObject
        {
            ["version"] = A2uiConstants.Version10,
            ["callRendererFunction"] = body,
        };
    }

    private static JsonObject UnwrapResponse(JsonObject response)
    {
        JsonObject body;
        if (response.ContainsKey("version") || response.ContainsKey("rendererFunctionResponse"))
        {
            var version = response["version"] is JsonValue vv && vv.TryGetValue<string>(out var vs) ? vs : null;
            if (version != A2uiConstants.Version10)
            {
                var formattedVersion = version is null ? "null" : JsonValue.Create(version)!.ToJsonString();
                throw new A2uiValidationError(
                    $"rendererFunctionResponse requires protocol version '1.0', got {formattedVersion}.");
            }

            if (response.Any(kv => kv.Key is not ("version" or "rendererFunctionResponse")) ||
                response["rendererFunctionResponse"] is not JsonObject inner)
            {
                throw new A2uiValidationError(
                    "A rendererFunctionResponse message must contain 'version' and a 'rendererFunctionResponse' object.");
            }

            body = inner;
        }
        else
        {
            body = response;
        }

        if (body["functionCallId"] is not JsonValue cidVal ||
            !cidVal.TryGetValue<string>(out var callId) ||
            string.IsNullOrEmpty(callId))
        {
            throw new A2uiValidationError("rendererFunctionResponse requires a non-empty string 'functionCallId'.");
        }

        if (body.Any(kv => kv.Key is not ("functionCallId" or "value" or "error")))
        {
            throw new A2uiValidationError("rendererFunctionResponse has unexpected properties.");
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
            if (body["error"] is not JsonObject errObj ||
                errObj["code"] is not JsonValue ecv ||
                !ecv.TryGetValue<string>(out var errCode) ||
                string.IsNullOrEmpty(errCode) ||
                errObj["message"] is not JsonValue emv ||
                !emv.TryGetValue<string>(out _) ||
                errObj.Any(kv => kv.Key is not ("code" or "message")))
            {
                throw new A2uiValidationError(
                    "rendererFunctionResponse error must be an object with non-empty string 'code' and string 'message'.");
            }
        }

        return body;
    }

    private static void ValidatePositiveTimeout(TimeSpan timeout, string paramName)
    {
        if (timeout <= TimeSpan.Zero || double.IsNaN(timeout.TotalSeconds) || double.IsInfinity(timeout.TotalSeconds))
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                $"{paramName} must be a finite positive number of seconds, got {timeout.TotalSeconds}.");
        }
    }

    private sealed record PendingCall(
        string CallId,
        TaskCompletionSource<JsonNode?> Completion,
        long DeadlineMs,
        TimeSpan Timeout,
        Timer? Timer);
}
