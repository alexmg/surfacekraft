namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Checks string length constraints.</summary>
public sealed class Length : FunctionCall
{
    public Length(DynamicString value, double? min = null, double? max = null, string? returnType = null)
        : base("length", BuildArgs(value, min, max), returnType)
    {
    }

    private static Dictionary<string, DynamicValue> BuildArgs(DynamicString value, double? min, double? max)
    {
        var args = new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value };
        if (min.HasValue) args["min"] = min.Value;
        if (max.HasValue) args["max"] = max.Value;
        return args;
    }
}
