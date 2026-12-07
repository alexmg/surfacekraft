namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Checks that the value is not null, undefined, or empty.</summary>
public sealed class Required : FunctionCall
{
    /// <summary>Initializes a new <see cref="Required"/> function call.</summary>
    /// <param name="value">The value to check for presence.</param>
    /// <param name="returnType">Optional expected return type override.</param>
    public Required(DynamicValue value, string? returnType = null)
        : base("required", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}
