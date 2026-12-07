namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Checks numeric range constraints.</summary>
public sealed class Numeric : FunctionCall
{
    /// <summary>Initializes a new <see cref="Numeric"/> function call.</summary>
    /// <param name="value">The numeric value to check against range constraints.</param>
    /// <param name="min">Optional inclusive minimum allowed value.</param>
    /// <param name="max">Optional inclusive maximum allowed value.</param>
    /// <param name="returnType">Optional expected return type override.</param>
    public Numeric(DynamicNumber value, double? min = null, double? max = null, string? returnType = null)
        : base("numeric", BuildArgs(value, min, max), returnType)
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
