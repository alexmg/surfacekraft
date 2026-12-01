using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>
/// A2UI v0.9 client-evaluated function call serializing to <c>{"call": "...", "args": {...}}</c>.
/// </summary>
public class FunctionCall : BuilderBaseModel, IEquatable<FunctionCall>
{
    internal FunctionCall()
    {
        Call = string.Empty;
    }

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

    [BuilderProperty("call", Required = true, Order = 0)]
    public string Call { get; set; }

    [BuilderProperty("args", Order = 1)]
    public Dictionary<string, DynamicValue>? Args { get; set; }

    [BuilderProperty("returnType", ValidationAliases = ["return_type"], Order = 2)]
    public string? ReturnType { get; set; }

    public static FunctionCall FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<FunctionCall>(json, options);

    public bool Equals(FunctionCall? other)
    {
        if (other is null)
        {
            return false;
        }

        return JsonNode.DeepEquals(ToJsonObject(), other.ToJsonObject());
    }

    public override bool Equals(object? obj) => obj is FunctionCall other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Call);
}
