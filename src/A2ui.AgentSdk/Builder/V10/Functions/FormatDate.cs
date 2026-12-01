namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Formats a timestamp into a string using a pattern (v1.0).</summary>
public sealed class FormatDate : FunctionCall
{
    public FormatDate(DynamicValue value, DynamicString format, string? catalogId = null)
        : base(
            "formatDate",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["format"] = format,
            },
            catalogId)
    {
    }
}
