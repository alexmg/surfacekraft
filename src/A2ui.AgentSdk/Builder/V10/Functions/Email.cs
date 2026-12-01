namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Checks that the value is a valid email address (v1.0).</summary>
public sealed class Email : FunctionCall
{
    public Email(DynamicString value, string? catalogId = null)
        : base("email", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}
