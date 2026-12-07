namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Checks that the value matches a regular expression string (v1.0).</summary>
public sealed class Regex : FunctionCall
{
    /// <summary>Initializes a new <see cref="Regex"/> validation function call (<c>@call: "regex"</c>).</summary>
    /// <param name="value">The string value to match against <paramref name="pattern"/>.</param>
    /// <param name="pattern">The regular expression pattern using the A2UI regex dialect.</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
    public Regex(DynamicString value, string pattern, string? catalogId = null)
        : base(
            "regex",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["pattern"] = pattern,
            },
            catalogId)
    {
    }
}
