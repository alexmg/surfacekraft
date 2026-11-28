using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using A2UI.AgentSdk.Exceptions;

namespace A2UI.AgentSdk.Builder;

[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)]
internal interface IOpenEnum
{
    string Value { get; }
    bool IsKnown { get; }
}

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

    public static implicit operator OpenEnum<TEnum>(TEnum value) => FromKnown(value);

    public static implicit operator OpenEnum<TEnum>(string value) => Parse(value, allowUnknown: false);

    public static bool operator ==(OpenEnum<TEnum> left, OpenEnum<TEnum> right) => left.Equals(right);

    public static bool operator !=(OpenEnum<TEnum> left, OpenEnum<TEnum> right) => !left.Equals(right);

    public static bool operator ==(OpenEnum<TEnum> left, TEnum right) => left.Equals(FromKnown(right));

    public static bool operator !=(OpenEnum<TEnum> left, TEnum right) => !left.Equals(FromKnown(right));

    public static bool operator ==(OpenEnum<TEnum> left, string? right) => string.Equals(left.Value, right, StringComparison.Ordinal);

    public static bool operator !=(OpenEnum<TEnum> left, string? right) => !string.Equals(left.Value, right, StringComparison.Ordinal);

    public bool Equals(OpenEnum<TEnum> other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj switch
    {
        OpenEnum<TEnum> other => Equals(other),
        TEnum enumVal => Equals(FromKnown(enumVal)),
        string s => string.Equals(Value, s, StringComparison.Ordinal),
        _ => false,
    };

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}

internal static class OpenEnumRegistry<TEnum> where TEnum : struct, Enum
{
    private static readonly Dictionary<TEnum, string> EnumToWire;
    private static readonly Dictionary<string, TEnum> WireToEnum;
    public static readonly IReadOnlyList<string> AllWireNames;

    [UnconditionalSuppressMessage("Trimming", "IL2090", Justification = "Enum static fields are always preserved by ILLink/NativeAOT when TEnum is instantiated.")]
    static OpenEnumRegistry()
    {
        EnumToWire = new Dictionary<TEnum, string>();
        WireToEnum = new Dictionary<string, TEnum>(StringComparer.Ordinal);
        var wireList = new List<string>();

        foreach (var field in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var value = (TEnum)field.GetValue(null)!;
            var attr = field.GetCustomAttribute<BuilderEnumValueAttribute>();
            var wireName = attr?.Value ?? ToCamelCase(field.Name);
            EnumToWire[value] = wireName;
            WireToEnum[wireName] = value;
            wireList.Add(wireName);
        }

        AllWireNames = wireList;
    }

    public static string GetWireName(TEnum value)
    {
        if (EnumToWire.TryGetValue(value, out var wire))
        {
            return wire;
        }

        throw new A2uiValidationError($"Invalid value '{value}' for enum '{typeof(TEnum).Name}'.");
    }

    public static bool TryGetEnum(string wireName, out TEnum value) =>
        WireToEnum.TryGetValue(wireName, out value);

    private static string ToCamelCase(string name) =>
        string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name[1..];
}

internal static class OpenEnumParser
{
    private static readonly ConcurrentDictionary<Type, Func<string, bool, object>> Parsers = new();

    public static bool IsOpenEnumType(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(OpenEnum<>);

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "OpenEnum<TEnum> implements IOpenEnum, which carries DynamicallyAccessedMembers(PublicMethods) preserving Parse.")]
    public static object Parse(Type openEnumType, string value, bool allowUnknown)
    {
        var parser = Parsers.GetOrAdd(openEnumType, static t =>
        {
            var method = t.GetMethod(nameof(OpenEnum<DayOfWeek>.Parse), BindingFlags.Public | BindingFlags.Static)!;
            return (str, allow) =>
            {
                try
                {
                    return method.Invoke(null, [str, allow])!;
                }
                catch (TargetInvocationException tie) when (tie.InnerException is not null)
                {
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(tie.InnerException).Throw();
                    throw;
                }
            };
        });

        return parser(value, allowUnknown);
    }
}
