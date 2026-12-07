using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Core;

/// <summary>
/// Unicode UAX #31 identifier validation and A2UI v1.0 metadata validation helpers.
/// </summary>
public static class Uax31
{
    /// <summary>Returns <see langword="true"/> if <paramref name="name"/> is a valid UAX #31 identifier (optionally allowing a leading <c>@</c>).</summary>
    public static bool IsValidIdentifier(string? name, bool allowLeadingAt = false)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        var testName = allowLeadingAt && name.StartsWith('@') ? name[1..] : name;
        if (string.IsNullOrEmpty(testName))
        {
            return false;
        }

        if (!IsIdentifierRunes(testName))
        {
            return false;
        }

        string normalized;
        try
        {
            normalized = testName.Normalize(NormalizationForm.FormKC);
        }
        catch (ArgumentException)
        {
            return false;
        }

        return string.Equals(normalized, testName, StringComparison.Ordinal) || IsIdentifierRunes(normalized);
    }

    /// <summary>Asserts that <paramref name="name"/> is a valid UAX #31 identifier, throwing <see cref="A2uiCatalogError"/> otherwise.</summary>
    public static void AssertIdentifier(string? name, string context = "identifier", bool allowLeadingAt = false)
    {
        if (!IsValidIdentifier(name, allowLeadingAt))
        {
            throw new A2uiCatalogError($"Invalid UAX #31 {context}: '{name}'");
        }
    }

    /// <summary>Validates that <paramref name="metadata"/> contains only <c>extensions</c> keyed by valid UAX #31 identifiers.</summary>
    public static void ValidateMetadata(JsonNode? metadata, string context = "metadata")
    {
        if (metadata is null)
        {
            return;
        }

        if (metadata is not JsonObject obj)
        {
            throw new A2uiValidationError($"Expected {context} to be a dictionary, got {metadata.GetType().Name}.");
        }

        foreach (var kv in obj)
        {
            if (kv.Key != "extensions")
            {
                throw new A2uiValidationError(
                    $"Unexpected property '{kv.Key}' in {context}; only 'extensions' is allowed.");
            }
        }

        if (obj.TryGetPropertyValue("extensions", out var extNode))
        {
            if (extNode is not JsonObject extObj)
            {
                throw new A2uiValidationError(
                    $"Expected {context}.extensions to be a dictionary, got {extNode?.GetType().Name ?? "null"}.");
            }

            foreach (var kv in extObj)
            {
                if (!IsValidIdentifier(kv.Key))
                {
                    throw new A2uiValidationError(
                        $"Invalid UAX #31 extension identifier '{kv.Key}' in {context}.extensions.");
                }
            }
        }
    }

    /// <summary>Returns a cloned metadata object containing non-empty <c>extensions</c>, or <see langword="null"/> if empty.</summary>
    public static JsonObject? NormalizeMetadata(JsonObject? metadata)
    {
        if (metadata is null)
        {
            return null;
        }

        if (!metadata.TryGetPropertyValue("extensions", out var extNode) || extNode is not JsonObject extObj || extObj.Count == 0)
        {
            return null;
        }

        return new JsonObject
        {
            ["extensions"] = extObj.DeepClone()
        };
    }

    /// <summary>Deep-clones a metadata <see cref="JsonObject"/> if non-null.</summary>
    public static JsonObject? CloneMetadata(JsonObject? metadata) =>
        metadata?.DeepClone().AsObject();

    private static bool IsIdentifierRunes(string value)
    {
        var first = true;
        foreach (var rune in value.EnumerateRunes())
        {
            if (first)
            {
                if (!IsXidStart(rune) && rune.Value != '_')
                {
                    return false;
                }

                first = false;
            }
            else if (!IsXidContinue(rune))
            {
                return false;
            }
        }

        return !first;
    }

    internal static bool IsXidStart(Rune rune)
    {
        var category = Rune.GetUnicodeCategory(rune);
        return category is
            UnicodeCategory.UppercaseLetter or
            UnicodeCategory.LowercaseLetter or
            UnicodeCategory.TitlecaseLetter or
            UnicodeCategory.ModifierLetter or
            UnicodeCategory.OtherLetter or
            UnicodeCategory.LetterNumber
            || IsOtherIdStart(rune.Value);
    }

    internal static bool IsXidContinue(Rune rune)
    {
        if (IsXidStart(rune))
        {
            return true;
        }

        var category = Rune.GetUnicodeCategory(rune);
        return category is
            UnicodeCategory.NonSpacingMark or
            UnicodeCategory.SpacingCombiningMark or
            UnicodeCategory.DecimalDigitNumber or
            UnicodeCategory.ConnectorPunctuation
            || IsOtherIdContinue(rune.Value);
    }

    private static bool IsOtherIdStart(int cp) =>
        cp is 0x1885 or 0x1886 or 0x2118 or 0x212E or 0x309B or 0x309C;

    private static bool IsOtherIdContinue(int cp) =>
        cp is 0x00B7 or 0x0387 or (>= 0x1369 and <= 0x1371) or 0x19DA;
}
