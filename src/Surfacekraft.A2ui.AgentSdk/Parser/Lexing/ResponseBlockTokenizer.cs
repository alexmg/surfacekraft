using System.Text.RegularExpressions;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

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
        var scanner = new BlockScanner(content, start, end, options);
        return scanner.Scan();
    }

    private struct BlockScanner(string content, int start, int end, BlockTokenizerOptions options)
    {
        private readonly string _content = content;
        private readonly int _start = start;
        private readonly int _end = end;
        private readonly BlockTokenizerOptions _options = options;
        private int _pos = start;
        private LexerScanState _state = LexerScanState.InA2ui;
        private string? _stringDelim = null;
        private bool _tripleQuote = false;
        private bool _rawString = false;
        private string _blockClose = "";

        public (int CloseStart, int CloseEnd)? Scan()
        {
            while (_pos < _end)
            {
                switch (_state)
                {
                    case LexerScanState.InA2ui:
                        if (AdvanceInA2ui() is { } a2uiClose)
                            return a2uiClose;
                        break;
                    case LexerScanState.InString:
                        if (!AdvanceInString())
                            return null;
                        break;
                    case LexerScanState.InComment:
                        if (AdvanceInLineComment() is { } commentClose)
                            return commentClose;
                        break;
                    case LexerScanState.InBlockComment:
                        AdvanceInBlockComment();
                        break;
                }
            }

            return null;
        }

        private (int CloseStart, int CloseEnd)? AdvanceInA2ui()
        {
            if (TryMatchCloseTag() is { } closeSpan)
                return closeSpan;

            var ch = _content[_pos];
            if (TryStartRawString(ch) ||
                TryStartQuotedString(ch) ||
                TryStartBlockComment() ||
                TryStartLineComment())
            {
                return null;
            }

            _pos++;
            return null;
        }

        private bool TryStartRawString(char ch)
        {
            if (!_options.SupportRawStringPrefix ||
                ch is not ('r' or 'R') ||
                _pos + 1 >= _end ||
                _content[_pos + 1] != '"' ||
                (_pos != _start && (char.IsLetterOrDigit(_content[_pos - 1]) || _content[_pos - 1] == '_')))
            {
                return false;
            }

            _pos++;
            BeginString(_content[_pos], raw: true);
            return true;
        }

        private bool TryStartQuotedString(char ch)
        {
            if (!_options.StringDelimiters.Contains(ch))
                return false;

            BeginString(ch, raw: false);
            return true;
        }

        private void BeginString(char quoteChar, bool raw)
        {
            _rawString = raw;
            if (_pos + 2 < _end && _content[_pos + 1] == quoteChar && _content[_pos + 2] == quoteChar)
            {
                _stringDelim = new string(quoteChar, 3);
                _tripleQuote = true;
                _pos += 3;
            }
            else
            {
                _stringDelim = quoteChar.ToString();
                _tripleQuote = false;
                _pos += 1;
            }

            _state = LexerScanState.InString;
        }

        private bool TryStartBlockComment()
        {
            foreach (var (openMarker, closeMarker) in _options.BlockComments)
            {
                if (MatchesAt(openMarker))
                {
                    _pos += openMarker.Length;
                    _blockClose = closeMarker;
                    _state = LexerScanState.InBlockComment;
                    return true;
                }
            }

            return false;
        }

        private bool TryStartLineComment()
        {
            foreach (var cm in _options.SingleLineComments)
            {
                if (MatchesAt(cm))
                {
                    _pos += cm.Length;
                    _state = LexerScanState.InComment;
                    return true;
                }
            }

            return false;
        }

        private bool AdvanceInString()
        {
            if (!_rawString && _content[_pos] == '\\')
            {
                if (_pos + 1 >= _end)
                    return false;
                _pos += 2;
                return true;
            }

            if (_tripleQuote)
            {
                if (MatchesAt(_stringDelim!))
                {
                    _pos += 3;
                    _state = LexerScanState.InA2ui;
                    return true;
                }
            }
            else if (_content[_pos] == _stringDelim![0])
            {
                _pos++;
                _state = LexerScanState.InA2ui;
                return true;
            }

            _pos++;
            return true;
        }

        private (int CloseStart, int CloseEnd)? AdvanceInLineComment()
        {
            if (TryMatchCloseTag() is { } closeSpan)
                return closeSpan;

            if (_content[_pos] is '\n' or '\r')
                _state = LexerScanState.InA2ui;
            _pos++;
            return null;
        }

        private void AdvanceInBlockComment()
        {
            if (MatchesAt(_blockClose))
            {
                _pos += _blockClose.Length;
                _state = LexerScanState.InA2ui;
                return;
            }

            _pos++;
        }

        private (int CloseStart, int CloseEnd)? TryMatchCloseTag()
        {
            if (_content[_pos] != '<')
                return null;

            var closeMatch = MatchAt(_options.CloseTagPattern, _content, _pos, _end);
            return closeMatch is not null ? (_pos, _pos + closeMatch.Length) : null;
        }

        private readonly bool MatchesAt(string marker) =>
            _pos + marker.Length <= _end &&
            string.Compare(_content, _pos, marker, 0, marker.Length, StringComparison.Ordinal) == 0;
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
