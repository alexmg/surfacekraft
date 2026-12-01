namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Performs a logical NOT operation on a boolean value.</summary>
public sealed class Not : FunctionCall
{
    public Not(DynamicBoolean value, string? returnType = null)
        : base("not", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}
