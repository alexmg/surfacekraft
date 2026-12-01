namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Performs string interpolation of data model values and catalog functions.</summary>
public sealed class FormatString : FunctionCall
{
    public FormatString(DynamicString value, string? returnType = null)
        : base("formatString", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}
