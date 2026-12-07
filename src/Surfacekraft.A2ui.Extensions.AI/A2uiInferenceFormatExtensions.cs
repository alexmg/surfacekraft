namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Helpers for converting <see cref="A2uiInferenceFormat"/> values to wire names, tags, and diagnostic labels.
/// </summary>
public static class A2uiInferenceFormatExtensions
{
    /// <summary>Returns the wire name (<c>"express"</c> or <c>"json"</c>) for <paramref name="format"/>.</summary>
    public static string ToWireName(this A2uiInferenceFormat format) =>
        format switch
        {
            A2uiInferenceFormat.Express => "express",
            A2uiInferenceFormat.DirectJson => "json",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

    /// <summary>Returns the telemetry tag value (<c>"express"</c> or <c>"direct_json"</c>) for <paramref name="format"/>.</summary>
    public static string ToDiagnosticName(this A2uiInferenceFormat format) =>
        format switch
        {
            A2uiInferenceFormat.Express => "express",
            A2uiInferenceFormat.DirectJson => "direct_json",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

    /// <summary>Returns a human-readable display name for <paramref name="format"/>.</summary>
    public static string ToDisplayName(this A2uiInferenceFormat format) =>
        format switch
        {
            A2uiInferenceFormat.Express => "Express",
            A2uiInferenceFormat.DirectJson => "A2UI JSON",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

    /// <summary>Returns the expected opening XML-style sentinel tag for <paramref name="format"/>.</summary>
    public static string ExpectedBlockTag(this A2uiInferenceFormat format) =>
        format switch
        {
            A2uiInferenceFormat.Express => "<a2ui>",
            A2uiInferenceFormat.DirectJson => "<a2ui-json>",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

    /// <summary>Parses a format string (such as <c>"express"</c>, <c>"json"</c>, or <c>"direct_json"</c>) into <paramref name="format"/>.</summary>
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
