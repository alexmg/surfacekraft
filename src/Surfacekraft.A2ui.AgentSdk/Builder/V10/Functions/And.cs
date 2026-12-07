namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Performs a logical AND operation on a list of boolean values (v1.0).</summary>
public sealed class And : FunctionCall
{
    /// <summary>Initializes a new <see cref="And"/> function call (<c>@call: "and"</c>).</summary>
    /// <param name="values">The boolean values to evaluate (at least two items required by the schema).</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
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
