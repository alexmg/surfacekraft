namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Checks that the value is not null, undefined, or empty.</summary>
public sealed class Required : FunctionCall
{
    public Required(DynamicValue value, string? returnType = null)
        : base("required", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}
