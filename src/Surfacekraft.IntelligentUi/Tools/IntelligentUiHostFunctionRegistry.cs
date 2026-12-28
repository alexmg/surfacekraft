using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Thread-safe registry of server-mediated <see cref="IntelligentUiHostFunction"/> definitions,
/// with prompt advertisement formatting and single-use confirmation challenge tokens bound to
/// function name and canonical arguments.
/// </summary>
public sealed class IntelligentUiHostFunctionRegistry
{
    private readonly ConcurrentDictionary<string, IntelligentUiHostFunction> _functions = new(StringComparer.Ordinal);
    private readonly BoundedExpiringMap<string, PendingChallenge> _challenges;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new <see cref="IntelligentUiHostFunctionRegistry"/>.</summary>
    /// <remarks>
    /// <see cref="IntelligentUiHostFunctionPolicy.MaxPendingChallenges"/> is read once here, so set it on the policy before
    /// constructing the registry.
    /// </remarks>
    public IntelligentUiHostFunctionRegistry(
        IntelligentUiHostFunctionPolicy? policy = null,
        TimeProvider? timeProvider = null)
    {
        Policy = policy ?? new IntelligentUiHostFunctionPolicy();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _challenges = new BoundedExpiringMap<string, PendingChallenge>(
            Policy.MaxPendingChallenges,
            _timeProvider,
            StringComparer.Ordinal);
    }

    /// <summary>Gets the authorization policy applied to invocations against this registry.</summary>
    public IntelligentUiHostFunctionPolicy Policy { get; }

    /// <summary>Registers or replaces a typed host function.</summary>
    public IntelligentUiHostFunctionRegistry Register(IntelligentUiHostFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        _functions[function.Name] = function;
        return this;
    }

    /// <summary>Removes a registered host function by name.</summary>
    public bool Remove(string name) =>
        !string.IsNullOrWhiteSpace(name) && _functions.TryRemove(name.Trim(), out _);

    /// <summary>Attempts to retrieve a registered host function by name.</summary>
    public bool TryGet(string name, out IntelligentUiHostFunction? function)
    {
        function = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return _functions.TryGetValue(name.Trim(), out function);
    }

    /// <summary>Returns all registered host functions ordered deterministically by name.</summary>
    public IReadOnlyList<IntelligentUiHostFunction> GetAll() =>
        _functions.Values.OrderBy(static f => f.Name, StringComparer.Ordinal).ToList();

    /// <summary>Gets a value indicating whether at least one host function is registered.</summary>
    public bool HasFunctions => !_functions.IsEmpty;

    /// <summary>
    /// Formats registered host functions as a Markdown prompt section so the LLM knows exact
    /// <c>Websandbox.connection.remote.&lt;name&gt;(args)</c> signatures and argument schemas.
    /// </summary>
    public string? FormatPromptSection()
    {
        var functions = GetAll();
        if (functions.Count == 0)
        {
            return null;
        }

        var sb = new StringBuilder();
        sb.AppendLine("Available server-mediated host functions via `await Websandbox.connection.remote.<name>(args)`:");
        foreach (var fn in functions)
        {
            var accessNote = fn.DestructiveHint
                ? "destructive, requires user confirmation"
                : fn.ReadOnlyHint
                    ? "read-only"
                    : "mutating, requires user confirmation";
            sb.Append("- `Websandbox.connection.remote.").Append(fn.Name).Append("(args)` (")
                .Append(accessNote).Append("): ").AppendLine(fn.Description);
            sb.Append("  Schema: ").AppendLine(fn.ParametersSchema.GetRawText());
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>Builds a JSON array describing registered host functions for client snapshot metadata.</summary>
    public JsonArray BuildClientMetadata()
    {
        var arr = new JsonArray();
        foreach (var fn in GetAll())
        {
            arr.Add((JsonNode)new JsonObject
            {
                ["name"] = fn.Name,
                ["description"] = fn.Description,
                ["readOnlyHint"] = fn.ReadOnlyHint,
                ["destructiveHint"] = fn.DestructiveHint,
            });
        }

        return arr;
    }

    /// <summary>
    /// Issues a single-use cryptographic confirmation token bound to <paramref name="functionName"/>, <paramref name="arguments"/>,
    /// and <paramref name="sessionKey"/>. The token proves the server issued the challenge to this session for exactly these
    /// arguments; it does not itself prove a human approved the call, so the client UI must gate the second request.
    /// </summary>
    public string IssueConfirmationToken(string functionName, JsonObject? arguments, string? sessionKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionName);

        var bytes = RandomNumberGenerator.GetBytes(24);
        var token = Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var hash = ComputeArgumentsHash(arguments);
        _challenges.Set(
            token,
            new PendingChallenge(functionName.Trim(), hash, sessionKey),
            _timeProvider.GetUtcNow() + Policy.ConfirmationTokenTtl);
        return token;
    }

    /// <summary>Validates and atomically consumes a single-use confirmation token.</summary>
    public bool TryConsumeConfirmationToken(
        string? token,
        string functionName,
        JsonObject? arguments,
        string? sessionKey,
        out string errorCode,
        out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            errorCode = "token_required";
            errorMessage = "A server-issued confirmationToken is required.";
            return false;
        }

        var trimmed = token.Trim();
        if (!_challenges.TryPeek(trimmed, out var pending, out var expiresAt))
        {
            errorCode = "token_invalid";
            errorMessage = "Confirmation token is invalid or has already been consumed.";
            return false;
        }

        if (expiresAt <= _timeProvider.GetUtcNow())
        {
            _challenges.TryRemove(trimmed);
            errorCode = "token_expired";
            errorMessage = "Confirmation token has expired.";
            return false;
        }

        if (!string.Equals(pending.SessionKey, sessionKey, StringComparison.Ordinal))
        {
            errorCode = "session_mismatch";
            errorMessage = "Confirmation token does not belong to the active session.";
            return false;
        }

        if (!string.Equals(pending.FunctionName, functionName.Trim(), StringComparison.Ordinal))
        {
            errorCode = "function_mismatch";
            errorMessage = "Confirmation token was issued for a different host function.";
            return false;
        }

        if (!string.Equals(pending.ArgumentsHash, ComputeArgumentsHash(arguments), StringComparison.Ordinal))
        {
            errorCode = "arguments_mismatch";
            errorMessage = "Confirmation token does not match the submitted arguments.";
            return false;
        }

        if (!_challenges.TryRemove(trimmed))
        {
            errorCode = "token_invalid";
            errorMessage = "Confirmation token has already been consumed.";
            return false;
        }

        errorCode = string.Empty;
        errorMessage = string.Empty;
        return true;
    }

    private static string ComputeArgumentsHash(JsonObject? arguments)
    {
        var canonical = CanonicalizeNode(arguments ?? new JsonObject());
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes);
    }

    private static string CanonicalizeNode(JsonNode? node)
    {
        if (node is null)
        {
            return "null";
        }

        if (node is JsonObject obj)
        {
            var sb = new StringBuilder();
            sb.Append('{');
            var first = true;
            foreach (var kv in obj.OrderBy(static p => p.Key, StringComparer.Ordinal))
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(JsonValue.Create(kv.Key)!.ToJsonString()).Append(':').Append(CanonicalizeNode(kv.Value));
            }

            sb.Append('}');
            return sb.ToString();
        }

        if (node is JsonArray arr)
        {
            var sb = new StringBuilder();
            sb.Append('[');
            for (var i = 0; i < arr.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(CanonicalizeNode(arr[i]));
            }

            sb.Append(']');
            return sb.ToString();
        }

        return node.ToJsonString();
    }

    private sealed record PendingChallenge(string FunctionName, string ArgumentsHash, string? SessionKey);
}
