namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Performs a logical NOT operation on a boolean value (v1.0).</summary>
public sealed class Not : FunctionCall
{
    public Not(DynamicBoolean value, string? catalogId = null)
        : base("not", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}
