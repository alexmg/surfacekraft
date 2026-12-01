using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 dynamic boolean: literal <see cref="bool"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicBoolean : IBuilderValue, IEquatable<DynamicBoolean>
{
    public bool? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicBoolean(bool value) => Literal = value;

    public DynamicBoolean(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicBoolean(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator DynamicBoolean(bool value) => new(value);
    public static implicit operator DynamicBoolean(DataBinding binding) => new(binding);
    public static implicit operator DynamicBoolean(FunctionCall call) => new(call);

    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (Literal.HasValue)
        {
            return JsonValue.Create(Literal.Value);
        }

        if (Binding is not null)
        {
            return Binding.SerializeToJson(context);
        }

        return Call!.SerializeToJson(context);
    }

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
    }

    public static DynamicBoolean FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictBool(node, out var b))
        {
            return new DynamicBoolean(b);
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("path"))
            {
                return new DynamicBoolean(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new DynamicBoolean(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected boolean, DataBinding, or FunctionCall for DynamicBoolean.");
    }

    public bool Equals(DynamicBoolean? other) =>
        other is not null
        && Literal == other.Literal
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    public override bool Equals(object? obj) => obj is DynamicBoolean other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}
