namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Checks that the value is a valid email address.</summary>
public sealed class Email : FunctionCall
{
    public Email(DynamicString value, string? returnType = null)
        : base("email", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}
