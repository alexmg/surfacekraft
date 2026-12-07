namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Checks numeric range constraints (v1.0).</summary>
public sealed class Numeric : FunctionCall
{
    /// <summary>Initializes a new <see cref="Numeric"/> validation function call (<c>@call: "numeric"</c>).</summary>
    /// <param name="value">The numeric value whose range is validated.</param>
    /// <param name="min">Optional minimum allowed value.</param>
    /// <param name="max">Optional maximum allowed value.</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
    public Numeric(DynamicNumber value, double? min = null, double? max = null, string? catalogId = null)
        : base("numeric", BuildArgs(value, min, max), catalogId)
    {
    }

    private static Dictionary<string, DynamicValue> BuildArgs(DynamicNumber value, double? min, double? max)
    {
        var args = new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value };
        if (min.HasValue) args["min"] = min.Value;
        if (max.HasValue) args["max"] = max.Value;
        return args;
    }
}
