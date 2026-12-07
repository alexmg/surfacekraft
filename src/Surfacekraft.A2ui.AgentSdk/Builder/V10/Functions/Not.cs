namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Performs a logical NOT operation on a boolean value (v1.0).</summary>
public sealed class Not : FunctionCall
{
    /// <summary>Initializes a new <see cref="Not"/> function call (<c>@call: "not"</c>).</summary>
    /// <param name="value">The boolean value to negate.</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
    public Not(DynamicBoolean value, string? catalogId = null)
        : base("not", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}
