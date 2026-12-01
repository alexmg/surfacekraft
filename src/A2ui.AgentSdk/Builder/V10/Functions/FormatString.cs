namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Performs string interpolation of data model values and catalog functions (v1.0).</summary>
public sealed class FormatString : FunctionCall
{
    public FormatString(DynamicString value, string? catalogId = null)
        : base("formatString", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}
