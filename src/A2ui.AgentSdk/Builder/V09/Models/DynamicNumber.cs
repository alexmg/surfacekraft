using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 dynamic number: literal number, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicNumber : IBuilderValue, IEquatable<DynamicNumber>
{
    public long? IntLiteral { get; }
    public double? FloatLiteral { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicNumber(long value) => IntLiteral = value;
    public DynamicNumber(int value) => IntLiteral = value;
    public DynamicNumber(double value) => FloatLiteral = value;
    public DynamicNumber(float value) => FloatLiteral = value;
    public DynamicNumber(decimal value) => FloatLiteral = (double)value;

    public DynamicNumber(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicNumber(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public double? NumericValue => IntLiteral.HasValue ? IntLiteral.Value : FloatLiteral;

    public static implicit operator DynamicNumber(int value) => new(value);
    public static implicit operator DynamicNumber(long value) => new(value);
    public static implicit operator DynamicNumber(double value) => new(value);
    public static implicit operator DynamicNumber(float value) => new(value);
    public static implicit operator DynamicNumber(decimal value) => new(value);
    public static implicit operator DynamicNumber(DataBinding binding) => new(binding);
    public static implicit operator DynamicNumber(FunctionCall call) => new(call);

    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (IntLiteral.HasValue)
        {
            return JsonValue.Create(IntLiteral.Value);
        }

        if (FloatLiteral.HasValue)
        {
            return JsonValue.Create(FloatLiteral.Value);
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

    public static DynamicNumber FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictInt64(node, out var lv))
        {
            return new DynamicNumber(lv);
        }

        if (BuilderSerializer.TryGetStrictDouble(node, out var dv))
        {
            return new DynamicNumber(dv);
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("path"))
            {
                return new DynamicNumber(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new DynamicNumber(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected number, DataBinding, or FunctionCall for DynamicNumber.");
    }

    public bool Equals(DynamicNumber? other)
    {
        if (other is null)
        {
            return false;
        }

        return IntLiteral == other.IntLiteral
               && Nullable.Equals(FloatLiteral, other.FloatLiteral)
               && Equals(Binding, other.Binding)
               && Equals(Call, other.Call);
    }

    public override bool Equals(object? obj) => obj is DynamicNumber other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(IntLiteral, FloatLiteral, Binding, Call);
}
