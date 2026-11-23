using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Utils;

/// <summary>
/// Helpers for reading and writing component envelope fields across protocol versions.
/// In v1.0+, <c>catalogId</c>, <c>checks</c>, and <c>metadata</c> on a component use the <c>@</c> prefix
/// unless the component schema declares a custom property of the same bare name.
/// </summary>
public static class ComponentEnvelope
{
    private static readonly HashSet<string> AtEnvelopeFields = ["catalogId", "checks", "metadata"];
    private static readonly HashSet<string> AllEnvelopeKeys =
        ["id", "component", "weight", "catalogId", "@catalogId", "checks", "@checks", "metadata", "@metadata"];

    public static string EnvelopeKey(string field, bool atLeastV10)
    {
        if (atLeastV10 && AtEnvelopeFields.Contains(field))
            return $"@{field}";
        return field;
    }

    public static string? EnvelopeReadKey(
        JsonObject component,
        string field,
        bool atLeastV10,
        IReadOnlySet<string>? customEnvelopeProperties = null)
    {
        if (atLeastV10 && AtEnvelopeFields.Contains(field))
        {
            var atKey = $"@{field}";
            if (component.ContainsKey(atKey))
                return atKey;
            if (component.ContainsKey(field) && (customEnvelopeProperties is null || !customEnvelopeProperties.Contains(field)))
                return field;
            return null;
        }
        return component.ContainsKey(field) ? field : null;
    }

    public static JsonNode? GetEnvelopeValue(
        JsonObject component,
        string field,
        bool atLeastV10,
        IReadOnlySet<string>? customEnvelopeProperties = null)
    {
        var key = EnvelopeReadKey(component, field, atLeastV10, customEnvelopeProperties);
        return key is not null ? component[key] : null;
    }

    public static bool IsEnvelopeKey(
        string key,
        IReadOnlySet<string>? customEnvelopeProperties = null)
    {
        if (!AllEnvelopeKeys.Contains(key))
            return false;
        if (customEnvelopeProperties is not null && customEnvelopeProperties.Contains(key))
            return false;
        return true;
    }
}
