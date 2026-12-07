using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>
/// A2UI v0.9 dynamic enum: literal <typeparamref name="TEnum"/> (or <see cref="OpenEnum{TEnum}"/>),
/// <see cref="DataBinding"/> (<c>{"path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"call": "..."}</c>).
/// </summary>
/// <typeparam name="TEnum">The enum type represented by this dynamic value.</typeparam>
public sealed class DynamicEnum<TEnum> : BuilderUnionValue, IEquatable<DynamicEnum<TEnum>>
    where TEnum : struct, Enum
{
    /// <summary>The literal enum value, if this instance holds a literal.</summary>
    public OpenEnum<TEnum>? Literal { get; }

    /// <summary>The data binding, if this instance is bound to the data model.</summary>
    public DataBinding? Binding { get; }

    /// <summary>The client-side function call, if this instance is computed dynamically.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a <see cref="DynamicEnum{TEnum}"/> from a known enum member.</summary>
    /// <param name="value">The literal enum member.</param>
    public DynamicEnum(TEnum value) => Literal = value;

    /// <summary>Initializes a <see cref="DynamicEnum{TEnum}"/> from an <see cref="OpenEnum{TEnum}"/> value.</summary>
    /// <param name="value">The open-enum literal value.</param>
    public DynamicEnum(OpenEnum<TEnum> value) => Literal = value;

    /// <summary>Initializes a <see cref="DynamicEnum{TEnum}"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public DynamicEnum(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a <see cref="DynamicEnum{TEnum}"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The client-side function call.</param>
    public DynamicEnum(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Implicitly converts a <typeparamref name="TEnum"/> value to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="value">The literal enum member.</param>
    public static implicit operator DynamicEnum<TEnum>(TEnum value) => new(value);

    /// <summary>Implicitly converts an <see cref="OpenEnum{TEnum}"/> value to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="value">The open-enum value.</param>
    public static implicit operator DynamicEnum<TEnum>(OpenEnum<TEnum> value) => new(value);

    /// <summary>Implicitly converts a wire enum string to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="value">The wire enum string.</param>
    public static implicit operator DynamicEnum<TEnum>(string value) => new(OpenEnum<TEnum>.Parse(value, allowUnknown: false));

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public static implicit operator DynamicEnum<TEnum>(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="call">The client-side function call.</param>
    public static implicit operator DynamicEnum<TEnum>(FunctionCall call) => new(call);

    /// <inheritdoc />
    protected override object? GetInnerValue() =>
        Literal.HasValue ? Literal.Value : Binding is not null ? Binding : Call;

    /// <summary>Deserializes and validates a <see cref="DynamicEnum{TEnum}"/> from a wire <see cref="JsonNode"/>.</summary>
    /// <param name="node">The wire-format JSON node.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicEnum{TEnum}"/> instance.</returns>
    public static DynamicEnum<TEnum> FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictString(node, out var s))
        {
            return new DynamicEnum<TEnum>(OpenEnum<TEnum>.Parse(s, opts.AllowOpenEnums));
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("path"))
            {
                return new DynamicEnum<TEnum>(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new DynamicEnum<TEnum>(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError(
            $"Expected {typeof(TEnum).Name} string, DataBinding, or FunctionCall for DynamicEnum<{typeof(TEnum).Name}>.");
    }

    /// <inheritdoc />
    public bool Equals(DynamicEnum<TEnum>? other) =>
        other is not null
        && Nullable.Equals(Literal, other.Literal)
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    /// <inheritdoc />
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

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}
