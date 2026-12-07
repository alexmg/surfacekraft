using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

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
