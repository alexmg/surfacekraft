namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Checks that the value is a valid email address.</summary>
public sealed class Email : FunctionCall
{
    /// <summary>Initializes a new <see cref="Email"/> function call.</summary>
    /// <param name="value">The string value to validate as an email address.</param>
    /// <param name="returnType">Optional expected return type override.</param>
    public Email(DynamicString value, string? returnType = null)
        : base("email", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}
