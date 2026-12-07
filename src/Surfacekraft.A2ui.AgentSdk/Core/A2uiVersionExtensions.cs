using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Core;

/// <summary>
/// Helpers for parsing, formatting, and comparing <see cref="A2uiVersion"/> values and SemVer strings.
/// </summary>
public static class A2uiVersionExtensions
{
    private static readonly Regex SemVerPattern = new(
        @"^[vV]?(0|[1-9]\d*)\.(0|[1-9]\d*)(?:\.(0|[1-9]\d*))?(?:-((?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*))*))?(?:\+([0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*))?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Returns the canonical version string for <paramref name="version"/> (e.g., <c>"0.9"</c>, <c>"1.0"</c>).</summary>
    public static string Value(this A2uiVersion version) =>
        version switch
        {
            A2uiVersion.V08 => A2uiConstants.Version08,
            A2uiVersion.V09 => A2uiConstants.Version09,
            A2uiVersion.V091 => A2uiConstants.Version091,
            A2uiVersion.V10 => A2uiConstants.Version10,
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, null),
        };

    /// <summary>Returns the canonical wire protocol version string ("v0.8", "v0.9", "v0.9.1", "1.0").</summary>
    public static string WireValue(this A2uiVersion version) =>
        version switch
        {
            A2uiVersion.V08 => "v0.8",
            A2uiVersion.V09 => "v0.9",
            A2uiVersion.V091 => "v0.9.1",
            A2uiVersion.V10 => "1.0",
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, null),
        };

    /// <summary>Returns the canonical numeric version string ("0.8", "0.9", "0.9.1", "1.0").</summary>
    public static string CanonicalValue(this A2uiVersion version) =>
        version switch
        {
            A2uiVersion.V08 => "0.8",
            A2uiVersion.V09 => "0.9",
            A2uiVersion.V091 => "0.9.1",
            A2uiVersion.V10 => "1.0",
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, null),
        };

    /// <summary>Returns the server-to-client (or agent-to-renderer) schema filename for <paramref name="version"/>.</summary>
    public static string ServerToClientSchemaFile(this A2uiVersion version) =>
        version switch
        {
            A2uiVersion.V10 => "agent_to_renderer.json",
            _ => "server_to_client.json",
        };

    /// <summary>Returns the common-types schema filename for <paramref name="version"/>, or <see langword="null"/> for v0.8.</summary>
    public static string? CommonTypesSchemaFile(this A2uiVersion version) =>
        version switch
        {
            A2uiVersion.V08 => null,
            A2uiVersion.V09 => "common_types.json",
            A2uiVersion.V091 => "common_types.json",
            A2uiVersion.V10 => "common_types.json",
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, null),
        };

    /// <summary>Normalizes a version string by trimming whitespace, stripping leading <c>v</c>, and converting underscores to dots.</summary>
    public static string NormalizeVersionString(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return string.Empty;
        }

        var text = version.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
        {
            text = text[1..];
        }

        var minusIdx = text.IndexOf('-');
        var plusIdx = text.IndexOf('+');
        var splitIdx = text.Length;
        if (minusIdx >= 0 && plusIdx >= 0)
        {
            splitIdx = Math.Min(minusIdx, plusIdx);
        }
        else if (minusIdx >= 0)
        {
            splitIdx = minusIdx;
        }
        else if (plusIdx >= 0)
        {
            splitIdx = plusIdx;
        }

        var core = text[..splitIdx].Replace('_', '.');
        return $"{core}{text[splitIdx..]}";
    }

    /// <summary>Parses a semantic version string into a <see cref="SemVer"/> record, or returns <see langword="null"/> if invalid.</summary>
    public static SemVer? ParseSemVer(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return null;
        }

        var match = SemVerPattern.Match(version.Trim());
        if (!match.Success)
        {
            return null;
        }

        if (!int.TryParse(match.Groups[1].Value, out var major) ||
            !int.TryParse(match.Groups[2].Value, out var minor))
        {
            return null;
        }

        var patch = 0;
        if (match.Groups[3].Success && !int.TryParse(match.Groups[3].Value, out patch))
        {
            return null;
        }

        var prerelease = match.Groups[4].Success
            ? match.Groups[4].Value.Split('.', StringSplitOptions.RemoveEmptyEntries)
            : [];
        var build = match.Groups[5].Success
            ? match.Groups[5].Value.Split('.', StringSplitOptions.RemoveEmptyEntries)
            : [];

        return new SemVer(major, minor, patch, prerelease, build);
    }

    /// <summary>Normalizes and parses <paramref name="version"/> into a <see cref="SemVer"/> record, or returns <see langword="null"/> if invalid.</summary>
    public static SemVer? ToSemVer(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return null;
        }

        var raw = version.Trim();
        // Reject multiple leading v's like "vv1.0"
        if ((raw.StartsWith("vv", StringComparison.OrdinalIgnoreCase)) ||
            !SemVerPattern.IsMatch(NormalizeVersionString(raw)))
        {
            return null;
        }

        return ParseSemVer(NormalizeVersionString(raw));
    }

    /// <summary>Attempts to map a version string to a known <see cref="A2uiVersion"/>.</summary>
    public static bool TryToProtocolVersion(string? version, out A2uiVersion result)
    {
        result = default;
        var parsed = ToSemVer(version);
        if (parsed is null)
        {
            return false;
        }

        switch ((parsed.Major, parsed.Minor, parsed.Patch))
        {
            case (0, 8, 0):
                result = A2uiVersion.V08;
                return true;
            case (0, 9, 0):
                result = A2uiVersion.V09;
                return true;
            case (0, 9, 1):
                result = A2uiVersion.V091;
                return true;
            case (1, 0, 0):
                result = A2uiVersion.V10;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Maps <paramref name="version"/> to <see cref="A2uiVersion"/>, throwing <see cref="A2uiCatalogError"/> if unknown.</summary>
    public static A2uiVersion ToProtocolVersion(string? version)
    {
        if (TryToProtocolVersion(version, out var result))
        {
            return result;
        }

        throw new A2uiCatalogError($"Unknown protocol version: '{version}'");
    }

    /// <summary>Formats <paramref name="version"/> as a canonical version string (omitting <c>.0</c> patch when zero).</summary>
    public static string? ToCanonicalVersion(string? version)
    {
        var parsed = ToSemVer(version);
        if (parsed is null)
        {
            return null;
        }

        if (parsed.Patch == 0 && parsed.Prerelease.Count == 0 && parsed.Build.Count == 0)
        {
            return $"{parsed.Major}.{parsed.Minor}";
        }

        var pre = parsed.Prerelease.Count > 0 ? $"-{string.Join('.', parsed.Prerelease)}" : string.Empty;
        var bld = parsed.Build.Count > 0 ? $"+{string.Join('.', parsed.Build)}" : string.Empty;
        return $"{parsed.Major}.{parsed.Minor}.{parsed.Patch}{pre}{bld}";
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="version"/> is greater than or equal to <paramref name="minVersion"/>.</summary>
    public static bool IsAtLeastVersion(this A2uiVersion version, A2uiVersion minVersion) =>
        version >= minVersion;

    /// <summary>Compares two SemVer strings and returns <see langword="true"/> if <paramref name="version"/> is at least <paramref name="minVersion"/>.</summary>
    public static bool IsAtLeastVersion(string? version, string minVersion)
    {
        var v1 = ToSemVer(version);
        var v2 = ToSemVer(minVersion);
        if (v1 is null || v2 is null)
            return false;
        if (v1.Major != v2.Major)
            return v1.Major > v2.Major;
        if (v1.Minor != v2.Minor)
            return v1.Minor > v2.Minor;
        return v1.Patch >= v2.Patch;
    }
}
