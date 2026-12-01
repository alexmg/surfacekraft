namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Checks that the value is not null, undefined, or empty (v1.0).</summary>
public sealed class Required : FunctionCall
{
    public Required(DynamicValue value, string? catalogId = null)
        : base("required", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}
