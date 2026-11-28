namespace A2ui.Extensions.AI;

/// <summary>
/// Selects the A2UI inference format used when prompting the model and parsing its responses.
/// </summary>
public enum A2uiInferenceFormat
{
    /// <summary>
    /// Compact A2UI Express DSL inside <c>&lt;a2ui&gt;...&lt;/a2ui&gt;</c> tags.
    /// </summary>
    Express,

    /// <summary>
    /// Direct A2UI JSON messages inside <c>&lt;a2ui-json&gt;...&lt;/a2ui-json&gt;</c> tags.
    /// </summary>
    DirectJson,
}

/// <summary>
/// Helpers for converting <see cref="A2uiInferenceFormat"/> values to wire names, tags, and diagnostic labels.
/// </summary>
public static class A2uiInferenceFormatExtensions
{
    public static string ToWireName(this A2uiInferenceFormat format) =>
        format switch
        {
            A2uiInferenceFormat.Express => "express",
            A2uiInferenceFormat.DirectJson => "json",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

    public static string ToDiagnosticName(this A2uiInferenceFormat format) =>
        format switch
        {
            A2uiInferenceFormat.Express => "express",
            A2uiInferenceFormat.DirectJson => "direct_json",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

    public static string ToDisplayName(this A2uiInferenceFormat format) =>
        format switch
        {
            A2uiInferenceFormat.Express => "Express",
            A2uiInferenceFormat.DirectJson => "A2UI JSON",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

    public static string ExpectedBlockTag(this A2uiInferenceFormat format) =>
        format switch
        {
            A2uiInferenceFormat.Express => "<a2ui>",
            A2uiInferenceFormat.DirectJson => "<a2ui-json>",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

    public static bool TryParse(string? value, out A2uiInferenceFormat format)
    {
        if (string.Equals(value, "express", StringComparison.OrdinalIgnoreCase))
        {
            format = A2uiInferenceFormat.Express;
            return true;
        }

        if (string.Equals(value, "json", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "direct_json", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "directjson", StringComparison.OrdinalIgnoreCase))
        {
            format = A2uiInferenceFormat.DirectJson;
            return true;
        }

        format = default;
        return false;
    }
}
