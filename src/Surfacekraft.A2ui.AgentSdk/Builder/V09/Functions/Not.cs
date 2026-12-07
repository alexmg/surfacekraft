namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Performs a logical NOT operation on a boolean value.</summary>
public sealed class Not : FunctionCall
{
    /// <summary>Initializes a new <see cref="Not"/> function call.</summary>
    /// <param name="value">The boolean value to negate.</param>
    /// <param name="returnType">Optional expected return type override.</param>
    public Not(DynamicBoolean value, string? returnType = null)
        : base("not", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}
