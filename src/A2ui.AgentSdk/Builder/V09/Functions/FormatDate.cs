namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Formats a timestamp into a string using a pattern.</summary>
public sealed class FormatDate : FunctionCall
{
    public FormatDate(DynamicValue value, DynamicString format, string? returnType = null)
        : base(
            "formatDate",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["format"] = format,
            },
            returnType)
    {
    }
}
