using System.Text.RegularExpressions;

namespace A2UI.AgentSdk.Parser;

/// <summary>
/// Options configuring <see cref="ResponseBlockTokenizer"/> for a specific inference format.
/// </summary>
internal sealed class BlockTokenizerOptions
{
    public required Regex OpenTagPattern { get; init; }
    public required Regex CloseTagPattern { get; init; }
    public required Regex PayloadStartPattern { get; init; }
    public IReadOnlySet<char> StringDelimiters { get; init; } = new HashSet<char> { '"' };
    public bool SupportRawStringPrefix { get; init; }
    public IReadOnlyList<string> SingleLineComments { get; init; } = [];
    public IReadOnlyList<(string Open, string Close)> BlockComments { get; init; } = [];
    public bool StripAdjacentBackticksAroundTags { get; init; }
}

/// <summary>
/// State-machine-based scanner that extracts wrapped and recovered format blocks from an LLM response.
/// Mirrors the reference BlockLexer + DirectJsonParser.unwrap rules.
/// </summary>
internal static partial class ResponseBlockTokenizer
{
    [GeneratedRegex(@"^```[a-zA-Z0-9_-]*\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex LeadingFenceRegex();

    [GeneratedRegex(@"\s*```[a-zA-Z0-9_-]*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex TrailingFenceRegex();

    [GeneratedRegex(@"^[ \t]*```[a-zA-Z0-9_-]*[ \t]*\r?\n?", RegexOptions.Multiline | RegexOptions.Compiled)]
    private static partial Regex OpenFenceRegex();

    [GeneratedRegex(@"\r?\n?[ \t]*```[ \t]*\r?\n?$", RegexOptions.Compiled)]
    private static partial Regex ClosingFenceEndRegex();

    public static readonly Regex ExpressPayloadStartRegex = new(
        @"^[ \t]*(?:surface\s*\(|deleteSurface\s*\(|\$[a-zA-Z0-9_/]*\s*=(?!=)|[a-zA-Z_][a-zA-Z0-9_]*\s*=(?!=))",
        RegexOptions.Multiline | RegexOptions.Compiled);

    public static readonly Regex JsonPayloadStartRegex = new(
        @"^[ \t]*(?:\[\s*(?:\{|\]|$)|\{\s*(?:""|\}|$))",
        RegexOptions.Multiline | RegexOptions.Compiled);

    public static string CleanMarkdownText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        var cleaned = text.Trim();
        cleaned = LeadingFenceRegex().Replace(cleaned, "", 1);
        cleaned = TrailingFenceRegex().Replace(cleaned, "", 1);
        cleaned = cleaned.Trim();
        return cleaned.Trim('`').Length == 0 ? "" : cleaned;
    }

    public static string CleanRawPayload(string text) =>
        CleanMarkdownText(text).Trim('`').Trim();

    public static List<RawResponsePart> Tokenize(string content, BlockTokenizerOptions options)
    {
        var parts = new List<RawResponsePart>();
        if (string.IsNullOrEmpty(content))
            return parts;

        var n = content.Length;
        var i = 0;
        var recoveredUnmatched = false;

        while (i < n)
        {
            var openMatch = options.OpenTagPattern.Match(content, i);
            var searchEnd = openMatch.Success ? openMatch.Index : n;
            if (!recoveredUnmatched && searchEnd > i)
            {
                var nextI = TryRecoverUnmatchedClose(parts, content, i, searchEnd, options);
                if (nextI.HasValue)
                {
                    recoveredUnmatched = true;
                    i = nextI.Value;
                    continue;
                }
            }

            if (!openMatch.Success)
                break;

            var textBefore = content[i..openMatch.Index];
            if (options.StripAdjacentBackticksAroundTags && textBefore.EndsWith('`'))
                textBefore = textBefore.TrimEnd('`');
            AddText(parts, textBefore);

            var bodyStart = openMatch.Index + openMatch.Length;
            var closeSpan = ScanBlock(content, bodyStart, n, options);
            if (closeSpan is null)
            {
                parts.Add(new RawResponsePart(
                    new RawA2uiPart(CleanRawPayload(content[bodyStart..])),
                    IsFinal: false));
                return parts;
            }

            var (closeStart, closeEnd) = closeSpan.Value;
            parts.Add(new RawResponsePart(
                new RawA2uiPart(CleanRawPayload(content[bodyStart..closeStart])),
                IsFinal: true));

            i = closeEnd;
            if (options.StripAdjacentBackticksAroundTags)
            {
                while (i < n && content[i] == '`')
                    i++;
            }
        }

        if (!recoveredUnmatched && i < n)
        {
            var nextI = TryRecoverUnmatchedClose(parts, content, i, n, options);
            if (nextI.HasValue)
                i = nextI.Value;
        }

        if (i < n)
            AddText(parts, content[i..]);

        return parts;
    }

    private static void AddText(List<RawResponsePart> parts, string text)
    {
        var cleaned = CleanMarkdownText(text);
        if (cleaned.Length > 0)
            parts.Add(new RawResponsePart(new TextPart(cleaned), IsFinal: true));
    }

    internal static (int CloseStart, int CloseEnd)? ScanBlock(
        string content,
        int start,
        int end,
        BlockTokenizerOptions options)
    {
        var i = start;
        var state = LexerScanState.InA2ui;
        string? stringDelim = null;
        var tripleQuote = false;
        var rawString = false;
        var blockClose = "";

        while (i < end)
        {
            if (state == LexerScanState.InA2ui)
            {
                if (content[i] == '<')
                {
                    var closeMatch = MatchAt(options.CloseTagPattern, content, i, end);
                    if (closeMatch is not null)
                        return (i, i + closeMatch.Length);
                }

                var ch = content[i];
                if (options.SupportRawStringPrefix &&
                    (ch is 'r' or 'R') &&
                    i + 1 < end &&
                    content[i + 1] == '"' &&
                    (i == start || (!char.IsLetterOrDigit(content[i - 1]) && content[i - 1] != '_')))
                {
                    rawString = true;
                    i++;
                    ch = content[i];
                    if (i + 2 < end && content[i + 1] == ch && content[i + 2] == ch)
                    {
                        stringDelim = new string(ch, 3);
                        tripleQuote = true;
                        i += 3;
                    }
                    else
                    {
                        stringDelim = ch.ToString();
                        tripleQuote = false;
                        i += 1;
                    }
                    state = LexerScanState.InString;
                    continue;
                }

                if (options.StringDelimiters.Contains(ch))
                {
                    rawString = false;
                    if (i + 2 < end && content[i + 1] == ch && content[i + 2] == ch)
                    {
                        stringDelim = new string(ch, 3);
                        tripleQuote = true;
                        i += 3;
                    }
                    else
                    {
                        stringDelim = ch.ToString();
                        tripleQuote = false;
                        i += 1;
                    }
                    state = LexerScanState.InString;
                    continue;
                }

                string? matchedBlockClose = null;
                foreach (var (openMarker, closeMarker) in options.BlockComments)
                {
                    if (i + openMarker.Length <= end &&
                        string.Compare(content, i, openMarker, 0, openMarker.Length, StringComparison.Ordinal) == 0)
                    {
                        i += openMarker.Length;
                        matchedBlockClose = closeMarker;
                        break;
                    }
                }
                if (matchedBlockClose is not null)
                {
                    blockClose = matchedBlockClose;
                    state = LexerScanState.InBlockComment;
                    continue;
                }

                var matchedLineComment = false;
                foreach (var cm in options.SingleLineComments)
                {
                    if (i + cm.Length <= end &&
                        string.Compare(content, i, cm, 0, cm.Length, StringComparison.Ordinal) == 0)
                    {
                        i += cm.Length;
                        state = LexerScanState.InComment;
                        matchedLineComment = true;
                        break;
                    }
                }
                if (matchedLineComment)
                    continue;

                i++;
                continue;
            }

            if (state == LexerScanState.InString)
            {
                if (!rawString && content[i] == '\\')
                {
                    if (i + 1 >= end)
                        break;
                    i += 2;
                    continue;
                }
                if (tripleQuote)
                {
                    if (i + 3 <= end &&
                        string.Compare(content, i, stringDelim, 0, 3, StringComparison.Ordinal) == 0)
                    {
                        i += 3;
                        state = LexerScanState.InA2ui;
                        continue;
                    }
                }
                else
                {
                    if (content[i] == stringDelim![0])
                    {
                        i++;
                        state = LexerScanState.InA2ui;
                        continue;
                    }
                }
                i++;
                continue;
            }

            if (state == LexerScanState.InComment)
            {
                if (content[i] == '<')
                {
                    var closeMatch = MatchAt(options.CloseTagPattern, content, i, end);
                    if (closeMatch is not null)
                        return (i, i + closeMatch.Length);
                }
                if (content[i] is '\n' or '\r')
                    state = LexerScanState.InA2ui;
                i++;
                continue;
            }

            if (state == LexerScanState.InBlockComment)
            {
                if (i + blockClose.Length <= end &&
                    string.Compare(content, i, blockClose, 0, blockClose.Length, StringComparison.Ordinal) == 0)
                {
                    i += blockClose.Length;
                    state = LexerScanState.InA2ui;
                    continue;
                }
                i++;
                continue;
            }
        }

        return null;
    }

    private static int? TryRecoverUnmatchedClose(
        List<RawResponsePart> parts,
        string content,
        int start,
        int searchEnd,
        BlockTokenizerOptions options)
    {
        var segment = content[start..searchEnd];
        if (!options.CloseTagPattern.IsMatch(segment))
            return null;

        var fences = OpenFenceRegex().Matches(segment);
        for (int idx = 0; idx < fences.Count; idx += 2)
        {
            var fence = fences[idx];
            var fenceEnd = fence.Index + fence.Length;
            var closeSpan = ScanBlock(segment, fenceEnd, segment.Length, options);
            if (closeSpan is null)
                continue;

            var (closeStart, closeEnd) = closeSpan.Value;
            var body = segment[fenceEnd..closeStart];
            var bodyStripped = ClosingFenceEndRegex().Replace(body, "");
            if (OpenFenceRegex().IsMatch(bodyStripped))
                continue;

            var rawContent = CleanRawPayload(bodyStripped);
            if (rawContent.Length == 0)
                continue;

            AddText(parts, segment[..fence.Index]);
            parts.Add(new RawResponsePart(new RawA2uiPart(rawContent), IsFinal: true));
            return start + closeEnd;
        }

        var searchFrom = 0;
        var pairIdx = 0;
        while (pairIdx + 1 < fences.Count)
        {
            var secondFence = fences[pairIdx + 1];
            var secondEnd = secondFence.Index + secondFence.Length;
            if (ScanBlock(segment, secondEnd, segment.Length, options) is null)
                break;
            searchFrom = secondEnd;
            pairIdx += 2;
        }

        var stmtMatch = options.PayloadStartPattern.Match(segment, searchFrom);
        if (!stmtMatch.Success)
            return null;

        var stmtCloseSpan = ScanBlock(segment, stmtMatch.Index, segment.Length, options);
        if (stmtCloseSpan is null)
            return null;

        var (stmtCloseStart, stmtCloseEnd) = stmtCloseSpan.Value;
        var recoveredRaw = CleanRawPayload(segment[stmtMatch.Index..stmtCloseStart]);
        if (recoveredRaw.Length == 0)
            return null;

        AddText(parts, segment[..stmtMatch.Index]);
        parts.Add(new RawResponsePart(new RawA2uiPart(recoveredRaw), IsFinal: true));
        return start + stmtCloseEnd;
    }

    private static Match? MatchAt(Regex pattern, string input, int pos, int end)
    {
        var slice = end < input.Length ? input[..end] : input;
        var m = pattern.Match(slice, pos);
        return m.Success && m.Index == pos ? m : null;
    }

    private enum LexerScanState
    {
        InA2ui,
        InString,
        InComment,
        InBlockComment,
    }
}
