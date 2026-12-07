using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Helpers for reading and writing component envelope fields across protocol versions.
/// In v1.0+, <c>catalogId</c>, <c>metadata</c>, <c>accessibility</c>, and <c>checks</c> on a component
/// use the <c>@</c> prefix unless the component schema declares a custom property of the same bare name.
/// </summary>
public static class ComponentEnvelope
{
    /// <summary>Canonical bare names of component envelope mixin properties.</summary>
    public static readonly IReadOnlyList<string> EnvelopeMixinNames =
        ["catalogId", "metadata", "accessibility", "checks"];

    /// <summary>Prefixed v1.0 component envelope mixin property keys (<c>@catalogId</c>, <c>@metadata</c>, <c>@accessibility</c>, <c>@checks</c>).</summary>
    public static readonly IReadOnlySet<string> AtEnvelopeMixinKeys =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "@catalogId",
            "@metadata",
            "@accessibility",
            "@checks",
        };

    private static readonly HashSet<string> AtEnvelopeFields =
        new(StringComparer.Ordinal) { "catalogId", "metadata", "accessibility", "checks" };

    private static readonly HashSet<string> AllEnvelopeKeys =
        new(StringComparer.Ordinal)
        {
            "id",
            "component",
            "weight",
            "catalogId",
            "@catalogId",
            "checks",
            "@checks",
            "metadata",
            "@metadata",
            "accessibility",
            "@accessibility",
        };

    /// <summary>Returns the wire-format property key for an envelope <paramref name="field"/> based on protocol version.</summary>
    public static string EnvelopeKey(string field, bool atLeastV10)
    {
        if (atLeastV10 && AtEnvelopeFields.Contains(field))
            return $"@{field}";
        return field;
    }

    /// <summary>Determines which key on <paramref name="component"/> holds the envelope <paramref name="field"/>, or <c>null</c> if absent.</summary>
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
            if (customEnvelopeProperties is not null && customEnvelopeProperties.Contains(field))
                return null;
            return component.ContainsKey(field) ? field : null;
        }
        return component.ContainsKey(field) ? field : null;
    }

    /// <summary>Reads an envelope property value from <paramref name="component"/>, respecting v1.0 <c>@</c>-prefix rules.</summary>
    public static JsonNode? GetEnvelopeValue(
        JsonObject component,
        string field,
        bool atLeastV10,
        IReadOnlySet<string>? customEnvelopeProperties = null)
    {
        var key = EnvelopeReadKey(component, field, atLeastV10, customEnvelopeProperties);
        return key is not null ? component[key] : null;
    }

    /// <summary>Determines whether <paramref name="key"/> is a reserved component envelope property.</summary>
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

    /// <summary>Determines whether <paramref name="key"/> is an active component envelope mixin key for the given protocol version.</summary>
    public static bool IsEnvelopeMixinKey(
        string key,
        bool atLeastV10,
        IReadOnlySet<string>? customEnvelopeProperties = null)
    {
        if (AtEnvelopeMixinKeys.Contains(key))
            return atLeastV10;
        return AtEnvelopeFields.Contains(key)
            && (customEnvelopeProperties is null || !customEnvelopeProperties.Contains(key));
    }
}
