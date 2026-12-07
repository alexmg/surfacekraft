namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Formats a timestamp into a string using a pattern (v1.0).</summary>
public sealed class FormatDate : FunctionCall
{
    /// <summary>Initializes a new <see cref="FormatDate"/> function call (<c>@call: "formatDate"</c>).</summary>
    /// <param name="value">The date or timestamp value to format.</param>
    /// <param name="format">A Unicode TR35 date pattern string (for example, <c>"MMM dd, yyyy"</c>).</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
    public FormatDate(DynamicValue value, DynamicString format, string? catalogId = null)
        : base(
            "formatDate",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["format"] = format,
            },
            catalogId)
    {
    }
}
