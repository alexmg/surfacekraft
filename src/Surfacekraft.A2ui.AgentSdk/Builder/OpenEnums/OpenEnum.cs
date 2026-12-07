using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Represents a catalog enum value that is strictly validated against <typeparamref name="TEnum"/>
/// during authoring, while preserving unrecognized forward-compatible wire strings when parsed
/// with <see cref="BuilderValidationOptions.OpenEnums"/>.
/// </summary>
public readonly struct OpenEnum<TEnum> : IOpenEnum, IEquatable<OpenEnum<TEnum>>
    where TEnum : struct, Enum
{
    private readonly string? _value;
    private readonly TEnum? _knownValue;

    private OpenEnum(string value, TEnum? knownValue)
    {
        _value = value;
        _knownValue = knownValue;
    }

    /// <summary>The wire string value.</summary>
    public string Value => _value ?? string.Empty;

    /// <summary>The strongly-typed enum value, or <see langword="null"/> if parsed as an unknown forward-compatible value.</summary>
    public TEnum? KnownValue => _knownValue;

    /// <summary>True when this value matches a known member of <typeparamref name="TEnum"/>.</summary>
    public bool IsKnown => _knownValue.HasValue;

    /// <summary>Creates an <see cref="OpenEnum{TEnum}"/> from a known enum member.</summary>
    public static OpenEnum<TEnum> FromKnown(TEnum value)
    {
        var wire = OpenEnumRegistry<TEnum>.GetWireName(value);
        return new OpenEnum<TEnum>(wire, value);
    }

    /// <summary>
    /// Parses a wire string into an <see cref="OpenEnum{TEnum}"/>.
    /// Rejects unknown values with <see cref="A2uiValidationError"/> unless <paramref name="allowUnknown"/> is true.
    /// </summary>
    public static OpenEnum<TEnum> Parse(string value, bool allowUnknown = false)
    {
        if (value is null)
        {
            throw new A2uiValidationError($"Expected string value for enum '{typeof(TEnum).Name}', got null.");
        }

        if (OpenEnumRegistry<TEnum>.TryGetEnum(value, out var known))
        {
            return new OpenEnum<TEnum>(OpenEnumRegistry<TEnum>.GetWireName(known), known);
        }

        if (allowUnknown)
        {
            return new OpenEnum<TEnum>(value, null);
        }

        var allowed = string.Join(", ", OpenEnumRegistry<TEnum>.AllWireNames.Select(v => $"'{v}'"));
        throw new A2uiValidationError(
            $"Invalid value '{value}' for {typeof(TEnum).Name}. Allowed values: {allowed}.");
    }

    /// <summary>Attempts to parse a wire string as a known member of <typeparamref name="TEnum"/>.</summary>
    public static bool TryParse(string? value, out OpenEnum<TEnum> result)
    {
        if (value is not null && OpenEnumRegistry<TEnum>.TryGetEnum(value, out var known))
        {
            result = new OpenEnum<TEnum>(OpenEnumRegistry<TEnum>.GetWireName(known), known);
            return true;
        }

        result = default;
        return false;
    }

    /// <summary>All known wire string values for <typeparamref name="TEnum"/>.</summary>
    public static IReadOnlyList<string> AllowedValues => OpenEnumRegistry<TEnum>.AllWireNames;

    /// <summary>Implicitly wraps a known <typeparamref name="TEnum"/> member in an <see cref="OpenEnum{TEnum}"/>.</summary>
    public static implicit operator OpenEnum<TEnum>(TEnum value) => FromKnown(value);

    /// <summary>Implicitly parses a known wire string into an <see cref="OpenEnum{TEnum}"/>.</summary>
    public static implicit operator OpenEnum<TEnum>(string value) => Parse(value, allowUnknown: false);

    /// <summary>Compares two <see cref="OpenEnum{TEnum}"/> values by ordinal wire value.</summary>
    public static bool operator ==(OpenEnum<TEnum> left, OpenEnum<TEnum> right) => left.Equals(right);

    /// <summary>Compares two <see cref="OpenEnum{TEnum}"/> values for inequality.</summary>
    public static bool operator !=(OpenEnum<TEnum> left, OpenEnum<TEnum> right) => !left.Equals(right);

    /// <summary>Compares an <see cref="OpenEnum{TEnum}"/> against a known <typeparamref name="TEnum"/> member.</summary>
    public static bool operator ==(OpenEnum<TEnum> left, TEnum right) => left.Equals(FromKnown(right));

    /// <summary>Compares an <see cref="OpenEnum{TEnum}"/> against a known <typeparamref name="TEnum"/> member for inequality.</summary>
    public static bool operator !=(OpenEnum<TEnum> left, TEnum right) => !left.Equals(FromKnown(right));

    /// <summary>Compares an <see cref="OpenEnum{TEnum}"/> wire value against a string.</summary>
    public static bool operator ==(OpenEnum<TEnum> left, string? right) => string.Equals(left.Value, right, StringComparison.Ordinal);

    /// <summary>Compares an <see cref="OpenEnum{TEnum}"/> wire value against a string for inequality.</summary>
    public static bool operator !=(OpenEnum<TEnum> left, string? right) => !string.Equals(left.Value, right, StringComparison.Ordinal);

    /// <inheritdoc />
    public bool Equals(OpenEnum<TEnum> other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj switch
    {
        OpenEnum<TEnum> other => Equals(other),
        TEnum enumVal => Equals(FromKnown(enumVal)),
        string s => string.Equals(Value, s, StringComparison.Ordinal),
        _ => false,
    };

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    /// <inheritdoc />
    public override string ToString() => Value;
}
