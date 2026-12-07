using System.Text;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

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
