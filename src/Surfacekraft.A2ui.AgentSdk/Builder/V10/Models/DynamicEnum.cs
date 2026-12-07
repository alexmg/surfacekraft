using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 dynamic enum: literal <typeparamref name="TEnum"/> (or <see cref="OpenEnum{TEnum}"/>),
/// <see cref="DataBinding"/> (<c>{"@path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"@call": "..."}</c>).
/// </summary>
/// <typeparam name="TEnum">The enum type represented by this dynamic value.</typeparam>
public sealed class DynamicEnum<TEnum> : BuilderUnionValue, IEquatable<DynamicEnum<TEnum>>
    where TEnum : struct, Enum
{
    /// <summary>Literal enum value, if constructed from a constant.</summary>
    public OpenEnum<TEnum>? Literal { get; }

    /// <summary>Data model binding, if constructed from a <see cref="DataBinding"/>.</summary>
    public DataBinding? Binding { get; }

    /// <summary>Function call expression, if constructed from a <see cref="FunctionCall"/>.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a new <see cref="DynamicEnum{TEnum}"/> from a known enum value.</summary>
    /// <param name="value">The literal enum value.</param>
    public DynamicEnum(TEnum value) => Literal = value;

    /// <summary>Initializes a new <see cref="DynamicEnum{TEnum}"/> from an <see cref="OpenEnum{TEnum}"/> value.</summary>
    /// <param name="value">The literal open-enum value.</param>
    public DynamicEnum(OpenEnum<TEnum> value) => Literal = value;

    /// <summary>Initializes a new <see cref="DynamicEnum{TEnum}"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data binding.</param>
    public DynamicEnum(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a new <see cref="DynamicEnum{TEnum}"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The function call.</param>
    public DynamicEnum(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Implicitly converts a <typeparamref name="TEnum"/> value to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="value">The literal enum value.</param>
    /// <returns>A <see cref="DynamicEnum{TEnum}"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicEnum<TEnum>(TEnum value) => new(value);

    /// <summary>Implicitly converts an <see cref="OpenEnum{TEnum}"/> value to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="value">The open-enum value.</param>
    /// <returns>A <see cref="DynamicEnum{TEnum}"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicEnum<TEnum>(OpenEnum<TEnum> value) => new(value);

    /// <summary>Implicitly converts a known wire string to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="value">The wire enum string.</param>
    /// <returns>A <see cref="DynamicEnum{TEnum}"/> wrapping the parsed enum value.</returns>
    public static implicit operator DynamicEnum<TEnum>(string value) => new(OpenEnum<TEnum>.Parse(value, allowUnknown: false));

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="binding">The data binding.</param>
    /// <returns>A <see cref="DynamicEnum{TEnum}"/> wrapping <paramref name="binding"/>.</returns>
    public static implicit operator DynamicEnum<TEnum>(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicEnum{TEnum}"/>.</summary>
    /// <param name="call">The function call.</param>
    /// <returns>A <see cref="DynamicEnum{TEnum}"/> wrapping <paramref name="call"/>.</returns>
    public static implicit operator DynamicEnum<TEnum>(FunctionCall call) => new(call);

    /// <inheritdoc />
    protected override object? GetInnerValue() =>
        Literal.HasValue ? Literal.Value : Binding is not null ? Binding : Call;

    /// <summary>Deserializes and validates a <see cref="DynamicEnum{TEnum}"/> from a JSON node.</summary>
    /// <param name="node">The wire-format JSON string, <c>@path</c> object, or <c>@call</c> object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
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
