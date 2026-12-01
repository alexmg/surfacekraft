namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Performs a logical AND operation on a list of boolean values.</summary>
public sealed class And : FunctionCall
{
    public And(IEnumerable<DynamicBoolean> values, string? returnType = null)
        : base(
            "and",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["values"] = DynamicValue.FromArray(values.Select(v => (DynamicValue)v)),
            },
            returnType)
    {
    }
}
