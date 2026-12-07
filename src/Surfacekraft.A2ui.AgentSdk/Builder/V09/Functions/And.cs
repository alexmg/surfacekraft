namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Performs a logical AND operation on a list of boolean values.</summary>
public sealed class And : FunctionCall
{
    /// <summary>Initializes a new <see cref="And"/> function call.</summary>
    /// <param name="values">The list of boolean values to evaluate.</param>
    /// <param name="returnType">Optional expected return type override; defaults to the base <see cref="FunctionCall"/> behavior.</param>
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
