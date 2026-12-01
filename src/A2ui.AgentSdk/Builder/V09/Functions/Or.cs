namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Performs a logical OR operation on a list of boolean values.</summary>
public sealed class Or : FunctionCall
{
    public Or(IEnumerable<DynamicBoolean> values, string? returnType = null)
        : base(
            "or",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["values"] = DynamicValue.FromArray(values.Select(v => (DynamicValue)v)),
            },
            returnType)
    {
    }
}
