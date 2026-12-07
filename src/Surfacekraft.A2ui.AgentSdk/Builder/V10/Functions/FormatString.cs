namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Performs string interpolation of data model values and catalog functions (v1.0).</summary>
public sealed class FormatString : FunctionCall
{
    /// <summary>Initializes a new <see cref="FormatString"/> function call (<c>@call: "formatString"</c>).</summary>
    /// <param name="value">The template string containing <c>${expression}</c> interpolation placeholders.</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
    public FormatString(DynamicString value, string? catalogId = null)
        : base("formatString", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}
