using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.Exceptions;

namespace A2UI.AgentSdk.Parser;

public static class PayloadFixer
{
    private static readonly Regex UnescapedBackslashPattern = new(
        @"\\(?![/""\\bfnrt]|u[0-9a-fA-F]{4})",
        RegexOptions.Compiled);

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

    public static string NormalizeSmartQuotes(string value) =>
        value
            .Replace('\u201C', '"')
            .Replace('\u201D', '"')
            .Replace('\u2018', '\'')
            .Replace('\u2019', '\'');

    public static string RemoveTrailingCommas(string value) =>
        Regex.Replace(value, @",(?=\s*[\]}])", string.Empty, RegexOptions.Compiled);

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
