namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Checks that the value is not null, undefined, or empty (v1.0).</summary>
public sealed class Required : FunctionCall
{
    /// <summary>Initializes a new <see cref="Required"/> validation function call (<c>@call: "required"</c>).</summary>
    /// <param name="value">The value to check for non-null, non-empty presence.</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
    public Required(DynamicValue value, string? catalogId = null)
        : base("required", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}
