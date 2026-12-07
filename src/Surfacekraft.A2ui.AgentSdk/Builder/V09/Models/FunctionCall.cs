using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>
/// A2UI v0.9 client-evaluated function call serializing to <c>{"call": "...", "args": {...}}</c>.
/// </summary>
public class FunctionCall : BuilderBaseModel, IEquatable<FunctionCall>
{
    internal FunctionCall()
    {
        Call = string.Empty;
    }

    /// <summary>Initializes a new <see cref="FunctionCall"/> instance.</summary>
    /// <param name="call">The non-empty name of the client-side function to invoke.</param>
    /// <param name="args">Optional named arguments passed to the function.</param>
    /// <param name="returnType">Optional expected return type hint (for example, <c>"string"</c>, <c>"boolean"</c>, <c>"void"</c>).</param>
    public FunctionCall(
        string call,
        IDictionary<string, DynamicValue>? args = null,
        string? returnType = null)
    {
        if (string.IsNullOrWhiteSpace(call))
        {
            throw new A2uiValidationError("FunctionCall requires a non-empty 'call' name.");
        }

        Call = call;
        Args = args is not null ? new Dictionary<string, DynamicValue>(args, StringComparer.Ordinal) : null;
        ReturnType = returnType;
    }

    /// <summary>The name of the client-side function to invoke.</summary>
    [BuilderProperty("call", Required = true, Order = 0)]
    public string Call { get; set; }

    /// <summary>Optional named arguments passed to the function.</summary>
    [BuilderProperty("args", Order = 1)]
    public Dictionary<string, DynamicValue>? Args { get; set; }

    /// <summary>Optional expected return type of the function call.</summary>
    [BuilderProperty("returnType", ValidationAliases = ["return_type"], Order = 2)]
    public string? ReturnType { get; set; }

    /// <summary>Deserializes and validates a <see cref="FunctionCall"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="FunctionCall"/> instance.</returns>
    public static FunctionCall FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<FunctionCall>(json, options);

    /// <inheritdoc />
    public bool Equals(FunctionCall? other)
    {
        if (other is null)
        {
            return false;
        }

        return JsonNode.DeepEquals(ToJsonObject(), other.ToJsonObject());
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is FunctionCall other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Call);
}
