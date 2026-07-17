using System.Text.RegularExpressions;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.Parser;

public static class A2uiResponseParser
{
    private static readonly Regex BlockPattern = new(
        $"{Regex.Escape(A2uiConstants.A2uiOpenTag)}(.*?){Regex.Escape(A2uiConstants.A2uiCloseTag)}",
        RegexOptions.Singleline | RegexOptions.Compiled);

    public static bool HasA2uiParts(string content) =>
        content.Contains(A2uiConstants.A2uiOpenTag, StringComparison.Ordinal) &&
        content.Contains(A2uiConstants.A2uiCloseTag, StringComparison.Ordinal);

    public static IReadOnlyList<ResponsePart> ParseResponseToParts(string content, A2uiValidator? validator = null)
    {
        var matches = BlockPattern.Matches(content);
        if (matches.Count == 0)
        {
            throw new InvalidOperationException(
                $"A2UI tags '{A2uiConstants.A2uiOpenTag}' and '{A2uiConstants.A2uiCloseTag}' not found in response.");
        }

        var parts = new List<ResponsePart>();
        var lastEnd = 0;
        foreach (Match match in matches)
        {
            var textPart = content[lastEnd..match.Index].Trim();
            var jsonString = match.Groups[1].Value;
            var cleaned = SanitizeJsonString(jsonString);
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                throw new InvalidOperationException("A2UI JSON part is empty.");
            }

            var json = PayloadFixer.ParseAndFix(cleaned);
            validator?.Validate(json);
            parts.Add(new ResponsePart(textPart, json));
            lastEnd = match.Index + match.Length;
        }

        var trailing = content[lastEnd..].Trim();
        if (!string.IsNullOrEmpty(trailing))
        {
            parts.Add(new ResponsePart(trailing));
        }

        return parts;
    }

    public static string SanitizeJsonString(string json) =>
        json.Trim()
            .Replace("```json", string.Empty, StringComparison.Ordinal)
            .Replace("```", string.Empty, StringComparison.Ordinal)
            .Trim();
}
