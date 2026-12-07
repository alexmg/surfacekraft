namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Checks that the value is a valid email address (v1.0).</summary>
public sealed class Email : FunctionCall
{
    /// <summary>Initializes a new <see cref="Email"/> validation function call (<c>@call: "email"</c>).</summary>
    /// <param name="value">The string value to validate as an email address.</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
    public Email(DynamicString value, string? catalogId = null)
        : base("email", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}
