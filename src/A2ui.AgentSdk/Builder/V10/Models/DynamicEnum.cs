using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 dynamic enum: literal <typeparamref name="TEnum"/> (or <see cref="OpenEnum{TEnum}"/>),
/// <see cref="DataBinding"/> (<c>{"@path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"@call": "..."}</c>).
/// </summary>
public sealed class DynamicEnum<TEnum> : BuilderUnionValue, IEquatable<DynamicEnum<TEnum>>
    where TEnum : struct, Enum
{
    public OpenEnum<TEnum>? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicEnum(TEnum value) => Literal = value;

    public DynamicEnum(OpenEnum<TEnum> value) => Literal = value;

    public DynamicEnum(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicEnum(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator DynamicEnum<TEnum>(TEnum value) => new(value);
    public static implicit operator DynamicEnum<TEnum>(OpenEnum<TEnum> value) => new(value);
    public static implicit operator DynamicEnum<TEnum>(string value) => new(OpenEnum<TEnum>.Parse(value, allowUnknown: false));
    public static implicit operator DynamicEnum<TEnum>(DataBinding binding) => new(binding);
    public static implicit operator DynamicEnum<TEnum>(FunctionCall call) => new(call);

    protected override object? GetInnerValue() =>
        Literal.HasValue ? Literal.Value : Binding is not null ? Binding : Call;

    public static DynamicEnum<TEnum> FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictString(node, out var s))
        {
            return new DynamicEnum<TEnum>(OpenEnum<TEnum>.Parse(s, opts.AllowOpenEnums));
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("@path"))
            {
                return new DynamicEnum<TEnum>(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new DynamicEnum<TEnum>(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError(
            $"Expected {typeof(TEnum).Name} string, DataBinding (@path), or FunctionCall (@call) for DynamicEnum<{typeof(TEnum).Name}>.");
    }

    public bool Equals(DynamicEnum<TEnum>? other) =>
        other is not null
        && Nullable.Equals(Literal, other.Literal)
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    public override bool Equals(object? obj) => obj switch
    {
        DynamicEnum<TEnum> other => Equals(other),
        TEnum enumVal => Literal.HasValue && Literal.Value.Equals(enumVal),
        OpenEnum<TEnum> openVal => Literal.HasValue && Literal.Value.Equals(openVal),
        string s => Literal.HasValue && string.Equals(Literal.Value.Value, s, StringComparison.Ordinal),
        DataBinding b => Binding is not null && Binding.Equals(b),
        FunctionCall f => Call is not null && Call.Equals(f),
        _ => false,
    };

    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}
