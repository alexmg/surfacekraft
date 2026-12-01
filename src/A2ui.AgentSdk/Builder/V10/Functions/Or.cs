namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Performs a logical OR operation on a list of boolean values (v1.0).</summary>
public sealed class Or : FunctionCall
{
    public Or(IEnumerable<DynamicBoolean> values, string? catalogId = null)
        : base(
            "or",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["values"] = DynamicValue.FromArray(values.Select(v => (DynamicValue)v)),
            },
            catalogId)
    {
    }
}
