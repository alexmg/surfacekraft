namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Checks that the value matches a regular expression string.</summary>
public sealed class Regex : FunctionCall
{
    /// <summary>Initializes a new <see cref="Regex"/> function call.</summary>
    /// <param name="value">The string value to match.</param>
    /// <param name="pattern">The regular expression pattern to match against.</param>
    /// <param name="returnType">Optional expected return type override.</param>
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
