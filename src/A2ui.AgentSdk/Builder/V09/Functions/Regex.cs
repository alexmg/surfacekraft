namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Checks that the value matches a regular expression string.</summary>
public sealed class Regex : FunctionCall
{
    public Regex(DynamicString value, string pattern, string? returnType = null)
        : base(
            "regex",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["pattern"] = pattern,
            },
            returnType)
    {
    }
}
