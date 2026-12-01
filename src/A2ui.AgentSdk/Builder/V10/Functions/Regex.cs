namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Checks that the value matches a regular expression string (v1.0).</summary>
public sealed class Regex : FunctionCall
{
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
