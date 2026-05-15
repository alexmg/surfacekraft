using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace A2UI.AgentSdk.Parser;

public static class PayloadFixer
{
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

    private static JsonArray Parse(string payload)
    {
        try
        {
            var node = JsonNode.Parse(payload) ?? throw new InvalidOperationException("Payload is empty.");
            return node switch
            {
                JsonArray array => array,
                JsonObject obj => new JsonArray(obj),
                _ => throw new InvalidOperationException("Payload must be a JSON object or array."),
            };
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to parse JSON: {ex.Message}", ex);
        }
    }
}
