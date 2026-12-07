namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Performs string interpolation of data model values and catalog functions.</summary>
public sealed class FormatString : FunctionCall
{
    /// <summary>Initializes a new <see cref="FormatString"/> function call.</summary>
    /// <param name="value">The template string containing <c>${expression}</c> interpolations.</param>
    /// <param name="returnType">Optional expected return type override.</param>
    public FormatString(DynamicString value, string? returnType = null)
        : base("formatString", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}
