namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Formats a timestamp into a string using a pattern.</summary>
public sealed class FormatDate : FunctionCall
{
    /// <summary>Initializes a new <see cref="FormatDate"/> function call.</summary>
    /// <param name="value">The date or timestamp value to format.</param>
    /// <param name="format">A Unicode TR35 date pattern string (for example, <c>"MMM dd, yyyy"</c>).</param>
    /// <param name="returnType">Optional expected return type override.</param>
    public FormatDate(DynamicValue value, DynamicString format, string? returnType = null)
        : base(
            "formatDate",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["format"] = format,
            },
            returnType)
    {
    }
}
