using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Parses complete LLM responses containing <c>&lt;a2ui-json&gt;</c> blocks into parts.
/// </summary>
public static class A2uiResponseParser
{
    private static readonly Regex OpenTagPattern = new(
        @"<a2ui-json(?:\s[^>]*)?>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex CloseTagPattern = new(
        @"</a2ui-json\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex LeadingFencePattern = new(
        @"^```[a-zA-Z0-9_-]*\s*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex TrailingFencePattern = new(
        @"\s*```[a-zA-Z0-9_-]*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Determines whether <paramref name="content"/> contains at least one paired <c>&lt;a2ui-json&gt;</c> block.
    /// </summary>
    public static bool HasA2uiParts(string content)
    {
        var openMatch = OpenTagPattern.Match(content);
        if (!openMatch.Success)
        {
            return false;
        }

        return ScanCloseTag(content, openMatch.Index + openMatch.Length) is not null;
    }

    /// <summary>
    /// Splits <paramref name="content"/> into alternating text and A2UI parts, optionally validating each payload.
    /// </summary>
    public static IReadOnlyList<ResponsePart> ParseResponseToParts(string content, A2uiValidator? validator = null)
    {
        var parts = new List<ResponsePart>();
        var lastEnd = 0;
        var foundBlock = false;

        while (lastEnd < content.Length)
        {
            var openMatch = OpenTagPattern.Match(content, lastEnd);
            if (!openMatch.Success)
            {
                break;
            }

            var bodyStart = openMatch.Index + openMatch.Length;
            var closeTagSpan = ScanCloseTag(content, bodyStart);
            if (closeTagSpan is null)
            {
                break;
            }

            foundBlock = true;
            var (closeStart, closeEnd) = closeTagSpan.Value;
            var textPart = content[lastEnd..openMatch.Index].Trim();
            var jsonString = content[bodyStart..closeStart];
            var cleaned = SanitizeJsonString(jsonString);
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                throw new A2uiParseError("A2UI JSON part is empty.");
            }

            var json = PayloadFixer.ParseAndFix(cleaned);
            validator?.Validate(json);
            parts.Add(new ResponsePart(textPart, json));
            lastEnd = closeEnd;
        }

        if (!foundBlock)
        {
            throw new A2uiParseError(
                $"A2UI tags '{A2uiConstants.A2uiOpenTag}' and '{A2uiConstants.A2uiCloseTag}' not found in response.");
        }

        var trailing = content[lastEnd..].Trim();
        if (!string.IsNullOrEmpty(trailing))
        {
            parts.Add(new ResponsePart(trailing));
        }

        return parts;
    }

    private static (int Start, int End)? ScanCloseTag(string content, int start)
    {
        var i = start;
        var n = content.Length;
        var inString = false;

        while (i < n)
        {
            if (inString)
            {
                if (content[i] == '\\')
                {
                    i += 2;
                    continue;
                }

                if (content[i] == '"')
                {
                    inString = false;
                }

                i++;
                continue;
            }

            if (content[i] == '"')
            {
                inString = true;
                i++;
                continue;
            }

            if (content[i] == '<')
            {
                var closeMatch = CloseTagPattern.Match(content, i);
                if (closeMatch.Success && closeMatch.Index == i)
                {
                    return (i, i + closeMatch.Length);
                }
            }

            i++;
        }

        return null;
    }

    /// <summary>
    /// Strips surrounding markdown code fences and whitespace from a raw JSON payload string.
    /// </summary>
    public static string SanitizeJsonString(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return string.Empty;
        }

        var trimmed = json.Trim();
        trimmed = LeadingFencePattern.Replace(trimmed, string.Empty, 1);
        trimmed = TrailingFencePattern.Replace(trimmed, string.Empty, 1);
        return trimmed.Trim().Trim('`').Trim();
    }
}
