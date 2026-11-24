using System.Text;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Exceptions;

namespace A2UI.AgentSdk.Transformers.Macros;

/// <summary>Protocol family targeted by an A2UI macro or <see cref="MacroExpander"/>.</summary>
public enum MacroVersionFamily
{
    V09,
    V10,
}

/// <summary>Error handling policy when expanding a macro fails at runtime.</summary>
public enum MacroErrorPolicy
{
    /// <summary>Log the error and retain the unexpanded component so valid siblings still expand.</summary>
    Passthrough,

    /// <summary>Throw <see cref="A2uiValidationError"/> immediately so retry/validation loops can catch it.</summary>
    Raise,
}

/// <summary>Protocol-level macro violation that always propagates regardless of <see cref="MacroErrorPolicy"/>.</summary>
internal sealed class MacroProtocolError : A2uiValidationError
{
    public MacroProtocolError(string message, Exception? innerException = null)
        : base(message, innerException: innerException)
    {
    }
}

internal static class MacroProtocolHelpers
{
    public static MacroVersionFamily NormalizeVersionFamily(string version)
    {
        if (!A2uiVersionExtensions.TryToProtocolVersion(version, out var pv))
        {
            throw new MacroProtocolError($"Unsupported macro protocol version: '{version}'.");
        }

        return NormalizeVersionFamily(pv, version);
    }

    public static MacroVersionFamily NormalizeVersionFamily(A2uiVersion version, string? raw = null) =>
        version switch
        {
            A2uiVersion.V09 or A2uiVersion.V091 => MacroVersionFamily.V09,
            A2uiVersion.V10 => MacroVersionFamily.V10,
            _ => throw new MacroProtocolError($"Unsupported macro protocol version: '{raw ?? version.CanonicalValue()}'."),
        };

    public static string ToVersionNumber(string version)
    {
        if (!A2uiVersionExtensions.TryToProtocolVersion(version, out var pv))
        {
            throw new MacroProtocolError($"Unsupported macro protocol version: '{version}'.");
        }

        return pv.CanonicalValue();
    }

    public static string FamilyDisplay(MacroVersionFamily family) =>
        family == MacroVersionFamily.V10 ? "1.0" : "0.9";

    public static void ValidateV10MacroName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new MacroProtocolError("Macro name must be a non-empty valid Unicode identifier.");
        }

        string normalized;
        try
        {
            normalized = name.Normalize(NormalizationForm.FormKC);
        }
        catch (ArgumentException)
        {
            throw new MacroProtocolError($"Macro name '{name}' must be a valid Unicode identifier.");
        }

        if (string.Equals(normalized, "Surface", StringComparison.Ordinal))
        {
            throw new MacroProtocolError(
                "Macro name 'Surface' is reserved and cannot be used as a component name.");
        }

        if (!Uax31.IsValidIdentifier(name))
        {
            throw new MacroProtocolError($"Macro name '{name}' must be a valid Unicode identifier.");
        }
    }
}
