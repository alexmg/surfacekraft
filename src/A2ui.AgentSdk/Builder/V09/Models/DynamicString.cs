using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 dynamic string: literal <see cref="string"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicString : IBuilderValue, IEquatable<DynamicString>
{
    public string? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Literal = value;
    }

    public DynamicString(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicString(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator DynamicString(string value) => new(value);
    public static implicit operator DynamicString(DataBinding binding) => new(binding);
    public static implicit operator DynamicString(FunctionCall call) => new(call);

    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (Literal is not null)
        {
            return JsonValue.Create(Literal);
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

    public static DynamicString FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictString(node, out var s))
        {
            return new DynamicString(s);
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("path"))
            {
                return new DynamicString(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new DynamicString(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected string, DataBinding, or FunctionCall for DynamicString.");
    }

    public bool Equals(DynamicString? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(Literal, other.Literal, StringComparison.Ordinal)
               && Equals(Binding, other.Binding)
               && Equals(Call, other.Call);
    }

    public override bool Equals(object? obj) => obj switch
    {
        DynamicString other => Equals(other),
        string s => Literal is not null && string.Equals(Literal, s, StringComparison.Ordinal),
        DataBinding b => Binding is not null && Binding.Equals(b),
        FunctionCall f => Call is not null && Call.Equals(f),
        _ => false,
    };

    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}
