using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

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
