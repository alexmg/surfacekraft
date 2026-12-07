using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Repairs common LLM formatting mistakes (such as smart quotes or trailing commas) and parses JSON payloads.
/// </summary>
public static class PayloadFixer
{
    private static readonly Regex UnescapedBackslashPattern = new(
        @"\\(?![/""\\bfnrt]|u[0-9a-fA-F]{4})",
        RegexOptions.Compiled);

    /// <summary>
    /// Repairs common JSON formatting defects in <paramref name="payload"/> and parses it as a <see cref="JsonArray"/>.
    /// </summary>
    public static JsonArray ParseAndFix(string payload)
    {
        var normalized = NormalizeSmartQuotes(payload);
        try
        {
            return Parse(normalized);
        }
        catch
        {
            var fixedPayload = RemoveTrailingCommas(normalized);
            return Parse(fixedPayload);
        }
    }

    /// <summary>
    /// Replaces typographic curly quotes in <paramref name="value"/> with ASCII quotes.
    /// </summary>
    public static string NormalizeSmartQuotes(string value) =>
        value
            .Replace('\u201C', '"')
            .Replace('\u201D', '"')
            .Replace('\u2018', '\'')
            .Replace('\u2019', '\'');

    /// <summary>
    /// Removes trailing commas immediately before closing <c>]</c> or <c>}</c> delimiters.
    /// </summary>
    public static string RemoveTrailingCommas(string value) =>
        Regex.Replace(value, @",(?=\s*[\]}])", string.Empty, RegexOptions.Compiled);

    /// <summary>
    /// Appends a missing closing <c>]</c> when <paramref name="value"/> starts with <c>[</c>.
    /// </summary>
    public static string FixMissingClosingBrackets(string value)
    {
        var trimmed = value.TrimEnd();
        if (trimmed.StartsWith('[') && !trimmed.EndsWith(']'))
            return trimmed + "]";
        return value;
    }

    private static JsonArray Parse(string payload)
    {
        try
        {
            var node = JsonNode.Parse(payload) ?? throw new A2uiParseError("Payload is empty.");
            return node switch
            {
                JsonArray array => array,
                JsonObject obj => new JsonArray(obj),
                _ => throw new A2uiParseError("Payload must be a JSON object or array."),
            };
        }
        catch (Exception ex) when (ex is not A2uiParseError)
        {
            var hint = UnescapedBackslashPattern.IsMatch(payload)
                ? " Unescaped backslash found in JSON string literal (use '\\\\' for literal backslashes)."
                : string.Empty;
            throw new A2uiParseError($"Failed to parse JSON: {ex.Message}{hint}");
        }
    }
}
