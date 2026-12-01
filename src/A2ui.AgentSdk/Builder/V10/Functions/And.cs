namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Performs a logical AND operation on a list of boolean values (v1.0).</summary>
public sealed class And : FunctionCall
{
    public And(IEnumerable<DynamicBoolean> values, string? catalogId = null)
        : base(
            "and",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["values"] = DynamicValue.FromArray(values.Select(v => (DynamicValue)v)),
            },
            catalogId)
    {
    }
}
