using System.Text.RegularExpressions;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Helpers for detecting, stripping, and scanning <c>&lt;a2ui&gt;</c> blocks in Express DSL responses.
/// </summary>
public static partial class ExpressBlocks
{
    /// <summary>
    /// Opening XML-style sentinel tag for Express DSL blocks.
    /// </summary>
    public const string OpenTag = "<a2ui>";

    /// <summary>
    /// Closing XML-style sentinel tag for Express DSL blocks.
    /// </summary>
    public const string CloseTag = "</a2ui>";

    /// <summary>
    /// Regular expression matching an opening <c>&lt;a2ui&gt;</c> tag with optional attributes.
    /// </summary>
    public static readonly Regex OpenTagRegex = new(@"<a2ui(?:\s[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Regular expression matching a closing <c>&lt;/a2ui&gt;</c> tag.
    /// </summary>
    public static readonly Regex CloseTagRegex = new(@"</a2ui\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Regular expression matching a partial opening <c>&lt;a2ui ...</c> tag at the end of a streaming chunk.
    /// </summary>
    public static readonly Regex OpenTagStartRegex = new(@"<a2ui\s[^>]*\z", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CloseTagStartRegex = new(@"</a2ui\s*\z", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [GeneratedRegex(@"^\s*(?:```[a-zA-Z0-9_-]*[ \t]*\r?\n|`+\s*)", RegexOptions.Compiled)]
    private static partial Regex LeadingFenceRegex();

    [GeneratedRegex(@"(?:\r?\n?[ \t]*```[a-zA-Z0-9_-]*|`+)\s*\z", RegexOptions.Compiled)]
    private static partial Regex TrailingFenceRegex();

    /// <summary>
    /// Strips surrounding markdown code fences from an Express DSL payload slice.
    /// </summary>
    /// <param name="text">The raw block text.</param>
    /// <param name="end">Optional exclusive end index within <paramref name="text"/>.</param>
    /// <returns>The cleaned Express DSL text, or <c>null</c> while only an incomplete opening fence is present.</returns>
    public static string? CleanExpressPayload(string text, int? end = null)
    {
        var slice = end.HasValue ? text[..end.Value] : text;
        var stripped = slice.TrimStart();
        if (stripped.Length > 0 && stripped.Length <= 3 && "```".StartsWith(stripped, StringComparison.Ordinal))
            return null;
        if (stripped.StartsWith("```", StringComparison.Ordinal) && !stripped.Contains('\n'))
            return null;
        var cleaned = LeadingFenceRegex().Replace(slice, "", 1);
        cleaned = TrailingFenceRegex().Replace(cleaned, "", 1);
        return cleaned;
    }

    /// <summary>
    /// Returns the index in <paramref name="text"/> where a partial <c>&lt;a2ui&gt;</c> opening tag may begin,
    /// or <c>text.Length</c> if no trailing tag prefix is present.
    /// </summary>
    /// <param name="text">The text buffer to inspect.</param>
    /// <returns>The start index to hold back from text emission, or <c>text.Length</c>.</returns>
    public static int PossibleOpenTagStart(string text)
    {
        var idx = text.IndexOf('<');
        while (idx >= 0)
        {
            if (IsTagPrefix(text, idx, OpenTag) || OpenTagStartRegex.IsMatch(text[idx..]))
                return idx;
            idx = text.IndexOf('<', idx + 1);
        }
        return text.Length;
    }

    internal static bool IsTagPrefix(string text, int idx, string tag)
    {
        var rem = text.Length - idx;
        return rem < tag.Length && tag.StartsWith(text[idx..], StringComparison.OrdinalIgnoreCase);
    }

    internal static (int? CloseStart, int ReadableEnd, int ResumePos) ScanExpressBlockFrom(string content, int start = 0)
    {
        var i = start;
        var n = content.Length;
        while (i < n)
        {
            var (nextI, completed) = SkipBlockLiteralOrComment(content, i, n);
            if (nextI > i)
            {
                if (!completed)
                    return (null, n, i);
                i = nextI;
                continue;
            }

            if (content[i] == '<')
            {
                var hit = CheckCloseTagAt(content, i);
                if (hit is not null)
                    return (hit.Value.CloseStart, hit.Value.ReadableEnd, i);
            }
            i++;
        }

        var resumePos = n > 0 && content[n - 1] is 'r' or 'R' or '/' or '-' ? n - 1 : n;
        return (null, n, resumePos);
    }

    private static (int NextI, bool Completed) SkipBlockLiteralOrComment(string content, int i, int n)
    {
        if (content[i] is 'r' or 'R' &&
            i + 1 < n &&
            content[i + 1] == '"' &&
            (i == 0 || (!char.IsLetterOrDigit(content[i - 1]) && content[i - 1] != '_')))
        {
            var end = SkipStringLiteral(content, i + 1, n, raw: true);
            return end.HasValue ? (end.Value, true) : (n, false);
        }

        if (content[i] == '"')
        {
            var end = SkipStringLiteral(content, i, n, raw: false);
            return end.HasValue ? (end.Value, true) : (n, false);
        }

        if (i + 2 <= n && string.Compare(content, i, "/*", 0, 2, StringComparison.Ordinal) == 0)
        {
            var endComment = content.IndexOf("*/", i + 2, StringComparison.Ordinal);
            return endComment >= 0 ? (endComment + 2, true) : (n, false);
        }

        if (content[i] == '#' ||
            (i + 2 <= n && (string.Compare(content, i, "//", 0, 2, StringComparison.Ordinal) == 0 ||
                            string.Compare(content, i, "--", 0, 2, StringComparison.Ordinal) == 0)))
        {
            var j = i + (content[i] == '#' ? 1 : 2);
            while (j < n && content[j] is not ('\n' or '\r'))
            {
                if (content[j] == '<' && CheckCloseTagAt(content, j) is not null)
                    return (j, true);
                j++;
            }
            return j < n ? (j + 1, true) : (n, false);
        }

        return (i, true);
    }

    private static (int? CloseStart, int ReadableEnd)? CheckCloseTagAt(string content, int i)
    {
        var tail = content[i..];
        var m = CloseTagRegex.Match(tail);
        if (m.Success && m.Index == 0)
            return (i, i);
        if (IsTagPrefix(content, i, CloseTag) || CloseTagStartRegex.IsMatch(tail))
            return (null, i);
        return null;
    }

    private static int? SkipStringLiteral(string content, int start, int n, bool raw)
    {
        var quote = content[start];
        var triple = start + 3 <= n && content[start] == quote && content[start + 1] == quote && content[start + 2] == quote;
        var delim = triple ? new string(quote, 3) : quote.ToString();
        var i = start + delim.Length;

        while (i < n)
        {
            if (!raw && content[i] == '\\')
            {
                if (i + 1 >= n)
                    return null;
                i += 2;
                continue;
            }
            if (i + delim.Length <= n && string.Compare(content, i, delim, 0, delim.Length, StringComparison.Ordinal) == 0)
            {
                var end = i + delim.Length;
                if (!triple && end == n && end - start == 2)
                    return null;
                return end;
            }
            i++;
        }

        return null;
    }
}
