namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Checks numeric range constraints (v1.0).</summary>
public sealed class Numeric : FunctionCall
{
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
