using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Streaming parser for A2UI Express responses, emitting prose <see cref="TextPart"/>s and incremental <see cref="A2uiPart"/> updates as <c>&lt;a2ui&gt;</c> blocks arrive.
/// </summary>
public sealed partial class ExpressResponseStream : ResponseStream
{
    [GeneratedRegex(@"(?:\s*```[a-zA-Z0-9_-]*[ \t]*(?:\r?\n[ \t]*)?|(?:^|(?<=\s))`{1,2})\z", RegexOptions.Compiled)]
    private static partial Regex OuterTrailingFenceRegex();

    [GeneratedRegex(@"(?:```[a-zA-Z0-9_-]*[ \t]*(?:\r?\n[ \t]*)?|`+)\z", RegexOptions.Compiled)]
    private static partial Regex OuterTrailingFencePrefixRegex();

    [GeneratedRegex(@"(?:^|(?<=\s))`{1,2}\z", RegexOptions.Compiled)]
    private static partial Regex OuterInlineOpenBacktickRegex();

    [GeneratedRegex(@"^\s*```[a-zA-Z0-9_-]*[ \t]*(?:\r?\n|\z)", RegexOptions.Compiled)]
    private static partial Regex OuterLeadingFenceRegex();

    [GeneratedRegex(@"^\s*(?:`{0,2}|```[a-zA-Z0-9_-]*[ \t]*\r?)\z", RegexOptions.Compiled)]
    private static partial Regex OuterLeadingFencePrefixRegex();

    [GeneratedRegex(@"^(?:\s*```[a-zA-Z0-9_-]*[ \t]*(?:\r?\n|\z)|`+)", RegexOptions.Compiled)]
    private static partial Regex OuterLeadingFenceInlineRegex();

    [GeneratedRegex(@"^(?:`+|\s*`{0,2}|\s*```[a-zA-Z0-9_-]*[ \t]*\r?)\z", RegexOptions.Compiled)]
    private static partial Regex OuterLeadingFenceInlinePrefixRegex();

    [GeneratedRegex(@"\s*```[a-zA-Z0-9_-]*[ \t]*\r?\n?\z", RegexOptions.Compiled)]
    private static partial Regex TrailingFenceCloseRegex();

    [GeneratedRegex(@"[a-zA-Z_][a-zA-Z0-9_]*", RegexOptions.Compiled)]
    private static partial Regex IdentRegex();

    [GeneratedRegex(@"^\s*\$(?<path>[a-zA-Z0-9_/]*)\s*=(?!=)", RegexOptions.Compiled)]
    private static partial Regex DataAssignRegex();

    private sealed class ScanCursor
    {
        public int Depth { get; set; }
        public bool HasToken { get; set; }
        public bool SawEquals { get; set; }
        public bool HasRhs { get; set; }
        public bool RhsClosed { get; set; }
        public int LastComplete { get; set; }

        public void ResetStatement(int pos)
        {
            HasToken = false;
            SawEquals = false;
            HasRhs = false;
            RhsClosed = false;
            LastComplete = pos;
        }
    }

    private sealed class OpenCallFrame(string name)
    {
        public string Name { get; } = name;
        public int ArgIndex { get; set; }
        public string? KwargName { get; set; }
        public string? LastIdent { get; set; }
    }

    private sealed class FragmentScanState
    {
        public List<char> Brackets { get; } = [];
        public List<OpenCallFrame> Calls { get; } = [];
        public string? LastIdent { get; set; }
    }

    private readonly ExpressParser _parser;
    private readonly ExpressCompiler _compiler;
    private readonly RendererState _state;
    private readonly bool _wrapped;
    private readonly bool _continues;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly TextRun _text = new();

    private bool _closed;
    private string _held = "";
    private bool _afterBlock;
    private bool _wrappedInInlineBackticks;
    private bool _inBlock;
    private bool _rejected;
    private string _block = "";
    private int _scanPos;
    private string _lastCompiledPrefix = "";
    private Dictionary<string, bool> _touched = new(StringComparer.Ordinal);
    private HashSet<string> _initialSurfaces;
    private ExpressStreamSession _session;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressResponseStream"/> class.
    /// </summary>
    /// <param name="catalogs">The A2UI catalogs used for compiling and validating streamed blocks.</param>
    /// <param name="state">Optional existing renderer state to update incrementally.</param>
    /// <param name="parser">Optional <see cref="ExpressParser"/> configuration to reuse.</param>
    /// <param name="wrapped">Whether Express blocks are wrapped in <c>&lt;a2ui&gt;...&lt;/a2ui&gt;</c> tags; when <see langword="false"/>, the entire stream is parsed as Express DSL.</param>
    /// <param name="afterRejectedBlock">Behavior after a malformed block when errors occur (<c>"end"</c> or <c>"continue"</c>).</param>
    /// <param name="progressiveKeys">Optional property or path keys eligible for progressive string-healing updates while streaming.</param>
    public ExpressResponseStream(
        IEnumerable<A2uiCatalog> catalogs,
        RendererState? state = null,
        ExpressParser? parser = null,
        bool wrapped = true,
        string afterRejectedBlock = "end",
        IEnumerable<string>? progressiveKeys = null)
    {
        var checkedCatalogs = CatalogHelpers.CheckMixedCatalogs(catalogs);
        _parser = parser ?? new ExpressParser(checkedCatalogs);
        _compiler = new ExpressCompiler(_parser.Catalogs, _parser.Version);
        _state = state ?? new RendererState(checkedCatalogs);
        _wrapped = wrapped;
        _continues = afterRejectedBlock == "continue";
        _progressiveKeys = progressiveKeys is not null
            ? new HashSet<string>(progressiveKeys, StringComparer.Ordinal)
            : _parser.ProgressiveKeys;
        _inBlock = !wrapped;
        _initialSurfaces = _state.Surfaces.Keys.ToHashSet(StringComparer.Ordinal);
        _session = NewSession();
    }

    /// <summary>
    /// Gets the live renderer state updated by this stream.
    /// </summary>
    public override RendererState? State => _state;

    /// <summary>
    /// Gets a value indicating whether the stream is currently inside an unclosed <c>&lt;a2ui&gt;</c> block.
    /// </summary>
    public override bool IsInBlock => !_closed && _inBlock;

    private ExpressStreamSession NewSession() =>
        _compiler.StartStream(_parser.SurfaceId, _parser.Version);

    private void ResetBlock()
    {
        _block = "";
        _scanPos = 0;
        _rejected = false;
        _lastCompiledPrefix = "";
        _touched.Clear();
        _initialSurfaces = _state.Surfaces.Keys.ToHashSet(StringComparer.Ordinal);
        _session = NewSession();
    }

    /// <summary>
    /// Appends a streamed chunk of text and returns any prose or A2UI protocol message parts ready to emit.
    /// </summary>
    /// <param name="chunk">The next chunk of streamed model output.</param>
    /// <returns>The <see cref="StreamPart"/> items produced from <paramref name="chunk"/>.</returns>
    public override IReadOnlyList<StreamPart> Append(string chunk)
    {
        if (_closed)
            throw new InvalidOperationException("The response stream is closed.");

        var parts = new List<StreamPart>();
        try
        {
            FeedCore(chunk, parts);
        }
        catch (Exception ex)
        {
            Fail(ex, parts);
            throw;
        }
        return parts;
    }

    /// <summary>
    /// Completes the stream, flushing any buffered trailing text or finalizing an open unwrapped block.
    /// </summary>
    /// <returns>Any remaining <see cref="StreamPart"/> items produced on finalization.</returns>
    public override IReadOnlyList<StreamPart> FinalizeStream()
    {
        if (_closed)
            return [];
        _closed = true;

        var parts = new List<StreamPart>();
        try
        {
            if (!_wrapped)
            {
                if (!_rejected)
                    ReadBlock(parts, () => FinishBlock(parts, _block.Length));
                return parts;
            }
            if (_inBlock)
            {
                if (!_rejected)
                    ReadBlock(parts, RaiseUnclosed);
                _state.MarkChecked(_touched.Keys);
                return parts;
            }
        }
        catch (Exception ex)
        {
            Fail(ex, parts);
            throw;
        }

        if (_held.Length > 0)
        {
            var rest = _held;
            _held = "";
            if (_afterBlock)
            {
                var leadingRe = _wrappedInInlineBackticks
                    ? OuterLeadingFenceInlineRegex()
                    : OuterLeadingFenceRegex();
                rest = leadingRe.Replace(rest, "", 1);
                _wrappedInInlineBackticks = false;
            }
            _text.Emit(parts, TrailingFenceCloseRegex().Replace(rest, "", 1));
        }
        return parts;
    }

    private static void RaiseUnclosed() =>
        throw new A2uiParseError(
            $"The response ended inside an {ExpressBlocks.OpenTag} block, before its {ExpressBlocks.CloseTag} tag.");

    private void Fail(Exception error, List<StreamPart> parts)
    {
        _closed = true;
        _state.MarkChecked(_touched.Keys);
        if (error is A2uiError a2uiErr)
        {
            a2uiErr.PartialResults = parts.Where(p => p is not ErrorPart).Cast<object>().ToList();
        }
    }

    private void ReadBlock(List<StreamPart> parts, Action step)
    {
        try
        {
            step();
        }
        catch (A2uiError err)
        {
            if (!_continues)
                throw;
            parts.Add(new ErrorPart(err));
            _state.MarkChecked(_touched.Keys);
            _rejected = true;
        }
    }

    private void FeedCore(string chunk, List<StreamPart> parts)
    {
        if (!_wrapped)
        {
            _block += chunk;
            if (!_rejected)
                ReadBlock(parts, () => EmitReady(parts, _block.Length));
            return;
        }

        var input = _held + chunk;
        _held = "";
        while (input.Length > 0)
        {
            if (_inBlock)
            {
                input = ConsumeBlockText(parts, input);
                continue;
            }
            if (_afterBlock)
            {
                var prefixRe = _wrappedInInlineBackticks
                    ? OuterLeadingFenceInlinePrefixRegex()
                    : OuterLeadingFencePrefixRegex();
                if (prefixRe.IsMatch(input))
                {
                    _held = input;
                    return;
                }
                _afterBlock = false;
                var leadingRe = _wrappedInInlineBackticks
                    ? OuterLeadingFenceInlineRegex()
                    : OuterLeadingFenceRegex();
                _wrappedInInlineBackticks = false;
                input = leadingRe.Replace(input, "", 1);
                continue;
            }
            input = ConsumeOutsideText(parts, input);
        }
    }

    private string ConsumeBlockText(List<StreamPart> parts, string input)
    {
        _block += input;
        var (closeStart, readableEnd, scanPos) = ExpressBlocks.ScanExpressBlockFrom(_block, _scanPos);
        _scanPos = scanPos;
        if (!closeStart.HasValue)
        {
            if (!_rejected)
                ReadBlock(parts, () => EmitReady(parts, readableEnd));
            return "";
        }

        var closeMatch = ExpressBlocks.CloseTagRegex.Match(_block, closeStart.Value);
        var remaining = _block[(closeMatch.Index + closeMatch.Length)..];
        if (!_rejected)
            ReadBlock(parts, () => FinishBlock(parts, closeStart.Value));
        _inBlock = false;
        _afterBlock = true;
        ResetBlock();
        return remaining;
    }

    private string ConsumeOutsideText(List<StreamPart> parts, string input)
    {
        var openMatch = ExpressBlocks.OpenTagRegex.Match(input);
        if (openMatch.Success)
        {
            var beforeOpen = input[..openMatch.Index];
            _wrappedInInlineBackticks = OuterInlineOpenBacktickRegex().IsMatch(beforeOpen);
            var textBefore = OuterTrailingFenceRegex().Replace(beforeOpen, "", 1);
            _text.Emit(parts, textBefore);
            _text.Reset();
            _inBlock = true;
            ResetBlock();
            return input[(openMatch.Index + openMatch.Length)..];
        }

        var tagStart = ExpressBlocks.PossibleOpenTagStart(input);
        var hold = PossibleFenceStart(input[..tagStart]);
        _text.Emit(parts, input[..hold]);
        _held = input[hold..];
        return "";
    }

    private static int PossibleFenceStart(string text)
    {
        var m = OuterTrailingFencePrefixRegex().Match(text);
        return m.Success ? m.Index : text.Length;
    }

    private void EmitReady(List<StreamPart> parts, int end)
    {
        var payload = ExpressBlocks.CleanExpressPayload(_block, end);
        if (string.IsNullOrWhiteSpace(payload))
            return;

        string completePrefix;
        string trailingFragment;
        if ((_lastCompiledPrefix.EndsWith('\n') || _lastCompiledPrefix.EndsWith(';')) &&
            payload.StartsWith(_lastCompiledPrefix, StringComparison.Ordinal))
        {
            var (tailComplete, trailing) = SplitCompleteStatements(
                payload[_lastCompiledPrefix.Length..], isFinal: false);
            completePrefix = _lastCompiledPrefix + tailComplete;
            trailingFragment = trailing;
        }
        else
        {
            (completePrefix, trailingFragment) = SplitCompleteStatements(payload, isFinal: false);
        }

        var prefixMessages = new List<JsonObject>();
        if (!string.IsNullOrWhiteSpace(completePrefix) && completePrefix != _lastCompiledPrefix)
        {
            var snap = _session.Snapshot();
            var savedTouched = new Dictionary<string, bool>(_touched, StringComparer.Ordinal);
            try
            {
                _state.RunInTransaction(() =>
                {
                    prefixMessages = CompileStep(completePrefix, isFinal: false, cachePrefix: true);
                    if (prefixMessages.Count > 0)
                        Apply(prefixMessages);
                });
                _lastCompiledPrefix = completePrefix;
            }
            catch
            {
                _session.Restore(snap);
                _touched = savedTouched;
                throw;
            }
        }

        var healedMessages = TryCompileAndApplyHealed(completePrefix, trailingFragment);
        var readyMessages = MergeSameSurfaceUpdates([.. prefixMessages, .. healedMessages]);
        if (readyMessages.Count > 0)
            parts.Add(new A2uiPart(MessageHelpers.ToMessageModels(readyMessages)));
    }

    private List<JsonObject> TryCompileAndApplyHealed(string completePrefix, string trailingFragment)
    {
        var healed = HealProgressiveFragment(trailingFragment, _compiler.Helpers, _progressiveKeys);
        if (healed is null)
            return [];

        var combined = !string.IsNullOrWhiteSpace(completePrefix)
            ? $"{completePrefix}\n{healed}"
            : healed;
        var snap = _session.Snapshot();
        var savedTouched = new Dictionary<string, bool>(_touched, StringComparer.Ordinal);
        try
        {
            List<JsonObject> msgs = [];
            _state.RunInTransaction(() =>
            {
                msgs = CompileStep(combined, isFinal: false, cachePrefix: false);
                if (msgs.Count > 0)
                    Apply(msgs);
            });
            return msgs;
        }
        catch (A2uiError)
        {
            _session.Restore(snap);
            _touched = savedTouched;
            return [];
        }
    }

    private void FinishBlock(List<StreamPart> parts, int end)
    {
        var payload = ExpressBlocks.CleanExpressPayload(_block, end) ?? "";
        List<JsonObject> models = [];
        _state.RunInTransaction(() =>
        {
            if (!_session.HasEmitted && _initialSurfaces.Count == 0)
            {
                List<JsonObject> rawModels;
                try
                {
                    rawModels = _parser.Compile(payload, isFinal: true);
                }
                catch (A2uiError)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    throw ExpressParser.WrapCompilationError(ex, payload);
                }
                Apply(rawModels);
                models = MessageHelpers.ToMessageModels(rawModels);
            }
            else
            {
                var messages = CompileStep(payload, isFinal: true, cachePrefix: true);
                if (messages.Count > 0)
                    Apply(messages);
                models = MessageHelpers.ToMessageModels(messages);
            }
            _state.CheckTopology(_touched.Keys);
        });
        if (models.Count > 0)
            parts.Add(new A2uiPart(models));
    }

    private List<JsonObject> CompileStep(string source, bool isFinal, bool cachePrefix = true)
    {
        try
        {
            return _session.CompileStep(
                source,
                isFinal: isFinal,
                existingSurfaces: _initialSurfaces,
                cachePrefix: cachePrefix);
        }
        catch (Exception ex) when (ex is not A2uiError)
        {
            throw ExpressParser.WrapCompilationError(ex, source);
        }
    }

    private void Apply(List<JsonObject> messages)
    {
        foreach (var (surfaceId, compId) in _session.SupersededComponents)
            _state.DropProvisionalComponent(surfaceId, compId);
        _session.SupersededComponents = [];
        foreach (var sid in _state.Apply(messages))
            _touched[sid] = true;
    }

    internal static (string CompletePrefix, string TrailingFragment) SplitCompleteStatements(
        string source,
        bool isFinal = false)
    {
        if (isFinal)
            return (source, "");

        var cur = new ScanCursor();
        var i = 0;
        var n = source.Length;
        while (i < n)
        {
            var (nextI, closedString) = StepStringOrComment(source, i, n);
            if (nextI > i)
            {
                if (closedString && cur.Depth == 0 && cur.SawEquals)
                {
                    cur.HasRhs = true;
                    cur.RhsClosed = true;
                    cur.LastComplete = nextI;
                }
                i = nextI;
                continue;
            }
            i = StepCodeChar(source, i, n, cur);
        }

        return (source[..cur.LastComplete], source[cur.LastComplete..]);
    }

    private static (int NextI, bool ClosedString) StepStringOrComment(string source, int i, int n)
    {
        if (source[i] is 'r' or 'R' && i + 1 < n && source[i + 1] == '"')
        {
            var end = ScanDoubleQuoted(source, i + 1, n, raw: true);
            if (!end.HasValue || (end.Value == n && end.Value - (i + 1) == 2))
                return (n, false);
            return (end.Value, true);
        }
        if (source[i] == '"')
        {
            var end = ScanDoubleQuoted(source, i, n, raw: false);
            if (!end.HasValue || (end.Value == n && end.Value - i == 2))
                return (n, false);
            return (end.Value, true);
        }
        if (i + 2 <= n && string.Compare(source, i, "/*", 0, 2, StringComparison.Ordinal) == 0)
        {
            var close = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
            return close >= 0 ? (close + 2, false) : (n, false);
        }
        if (source[i] == '#' ||
            (i + 2 <= n && (string.Compare(source, i, "//", 0, 2, StringComparison.Ordinal) == 0 ||
                            string.Compare(source, i, "--", 0, 2, StringComparison.Ordinal) == 0)))
        {
            var nl = source.IndexOf('\n', i);
            return nl >= 0 ? (nl, false) : (n, false);
        }
        return (i, false);
    }

    private static int? ScanDoubleQuoted(string source, int quoteStart, int n, bool raw)
    {
        var triple = quoteStart + 3 <= n &&
                     source[quoteStart] == '"' &&
                     source[quoteStart + 1] == '"' &&
                     source[quoteStart + 2] == '"';
        var delim = triple ? "\"\"\"" : "\"";
        var i = quoteStart + delim.Length;
        while (i < n)
        {
            if (!raw && source[i] == '\\')
            {
                if (i + 1 >= n)
                    return null;
                i += 2;
                continue;
            }
            if (i + delim.Length <= n && string.Compare(source, i, delim, 0, delim.Length, StringComparison.Ordinal) == 0)
                return i + delim.Length;
            i++;
        }
        return null;
    }

    private static int StepCodeChar(string source, int i, int n, ScanCursor cur)
    {
        var ch = source[i];
        if (ch is '(' or '[' or '{')
        {
            OnOpenBracket(cur);
        }
        else if (ch is ')' or ']' or '}')
        {
            OnCloseBracket(i, cur);
        }
        else if (cur.Depth == 0 && ch is '\n' or ';')
        {
            OnStatementSeparator(i, cur);
        }
        else if (!char.IsWhiteSpace(ch))
        {
            OnNonSpaceChar(source, i, n, cur);
        }
        return i + 1;
    }

    private static void OnOpenBracket(ScanCursor cur)
    {
        cur.Depth++;
        cur.HasToken = true;
        if (cur.SawEquals)
        {
            cur.HasRhs = true;
            cur.RhsClosed = false;
        }
    }

    private static void OnCloseBracket(int i, ScanCursor cur)
    {
        if (cur.Depth <= 0)
            return;
        cur.Depth--;
        if (cur.Depth == 0 && (cur.SawEquals || cur.HasToken))
        {
            cur.HasRhs = true;
            cur.RhsClosed = true;
            cur.LastComplete = i + 1;
        }
    }

    private static void OnStatementSeparator(int i, ScanCursor cur)
    {
        if (cur.RhsClosed || (cur.SawEquals && cur.HasRhs))
            cur.ResetStatement(i + 1);
        else if (!cur.HasToken)
            cur.LastComplete = i + 1;
    }

    private static void OnNonSpaceChar(string source, int i, int n, ScanCursor cur)
    {
        if (cur.Depth == 0 && source[i] == '=' && (i + 1 >= n || source[i + 1] != '='))
        {
            cur.SawEquals = true;
            cur.HasToken = true;
            return;
        }
        cur.HasToken = true;
        if (cur.Depth == 0 && cur.SawEquals)
            cur.HasRhs = true;
    }

    internal static string? HealProgressiveFragment(
        string fragment,
        IReadOnlyDictionary<string, CatalogSchemaHelper> helpers,
        IReadOnlySet<string> progressiveKeys)
    {
        if (progressiveKeys.Count == 0 || string.IsNullOrWhiteSpace(fragment))
            return null;

        var state = ScanFragmentForUnclosedString(fragment);
        if (state is null)
            return null;

        var (strStart, delim, isRaw, brackets, calls) = state.Value;
        var content = fragment[strStart..];
        if (IsUrlLike(content))
            return null;
        if (!IsProgressiveSlot(fragment, calls, helpers, progressiveKeys))
            return null;

        var healed = fragment;
        if (!isRaw && HasOddTrailingBackslashes(healed))
            healed = healed[..^1];
        if (delim == "\"\"\"" && healed[strStart..].EndsWith('"'))
        {
            if (isRaw)
                return null;
            healed = $"{healed[..^1]}\\\"";
        }

        var closingBrackets = new StringBuilder(brackets.Count);
        for (int b = brackets.Count - 1; b >= 0; b--)
        {
            closingBrackets.Append(ClosingDelimiter(brackets[b]));
        }
        return $"{healed}{delim}{closingBrackets}";
    }

    private static (int StrStart, string Delim, bool IsRaw, List<char> Brackets, List<OpenCallFrame> Calls)?
        ScanFragmentForUnclosedString(string fragment)
    {
        var i = 0;
        var n = fragment.Length;
        var st = new FragmentScanState();

        while (i < n)
        {
            var isRaw = fragment[i] is 'r' or 'R' && i + 1 < n && fragment[i + 1] == '"';
            if (isRaw || fragment[i] == '"')
            {
                var quotePos = isRaw ? i + 1 : i;
                var delim = quotePos + 3 <= n &&
                            fragment[quotePos] == '"' &&
                            fragment[quotePos + 1] == '"' &&
                            fragment[quotePos + 2] == '"'
                    ? "\"\"\""
                    : "\"";
                var end = ScanDoubleQuoted(fragment, quotePos, n, raw: isRaw);
                if (!end.HasValue)
                    return (quotePos + delim.Length, delim, isRaw, st.Brackets, st.Calls);
                i = end.Value;
                continue;
            }

            if (i + 2 <= n && string.Compare(fragment, i, "/*", 0, 2, StringComparison.Ordinal) == 0)
            {
                var close = fragment.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (close < 0)
                    return null;
                i = close + 2;
                continue;
            }
            if (fragment[i] == '#' ||
                (i + 2 <= n && (string.Compare(fragment, i, "//", 0, 2, StringComparison.Ordinal) == 0 ||
                                string.Compare(fragment, i, "--", 0, 2, StringComparison.Ordinal) == 0)))
            {
                var nl = fragment.IndexOf('\n', i);
                if (nl < 0)
                    return null;
                i = nl + 1;
                continue;
            }

            i = StepFragmentToken(fragment, i, st);
        }

        return null;
    }

    private static int StepFragmentToken(string fragment, int i, FragmentScanState st)
    {
        var m = IdentRegex().Match(fragment, i);
        if (m.Success && m.Index == i)
        {
            st.LastIdent = m.Value;
            if (st.Calls.Count > 0 && st.Brackets.Count > 0 && st.Brackets[^1] == '(')
                st.Calls[^1].LastIdent = st.LastIdent;
            return i + m.Length;
        }
        ApplyFragmentPunct(fragment[i], st);
        return i + 1;
    }

    private static void ApplyFragmentPunct(char ch, FragmentScanState st)
    {
        var inCallParens = st.Calls.Count > 0 && st.Brackets.Count > 0 && st.Brackets[^1] == '(';
        if (ch == '(')
        {
            st.Brackets.Add('(');
            st.Calls.Add(new OpenCallFrame(st.LastIdent ?? ""));
            st.LastIdent = null;
        }
        else if (ch is '[' or '{')
        {
            st.Brackets.Add(ch);
            st.LastIdent = null;
        }
        else if (ch is ')' or ']' or '}')
        {
            if (st.Brackets.Count > 0)
            {
                var popped = st.Brackets[^1];
                st.Brackets.RemoveAt(st.Brackets.Count - 1);
                if (popped == '(' && st.Calls.Count > 0)
                    st.Calls.RemoveAt(st.Calls.Count - 1);
            }
            st.LastIdent = null;
        }
        else if (ch == ',' && inCallParens)
        {
            st.Calls[^1].ArgIndex++;
            st.Calls[^1].KwargName = null;
            st.Calls[^1].LastIdent = null;
        }
        else if (ch == '=' && inCallParens && !string.IsNullOrEmpty(st.Calls[^1].LastIdent))
        {
            st.Calls[^1].KwargName = st.Calls[^1].LastIdent;
        }
        else if (!char.IsWhiteSpace(ch))
        {
            st.LastIdent = null;
        }
    }

    private static bool IsProgressiveSlot(
        string fragment,
        List<OpenCallFrame> calls,
        IReadOnlyDictionary<string, CatalogSchemaHelper> helpers,
        IReadOnlySet<string> progressiveKeys)
    {
        if (calls.Count == 0)
        {
            var match = DataAssignRegex().Match(fragment);
            if (!match.Success)
                return false;
            var path = match.Groups["path"].Value.TrimEnd('/');
            var slash = path.LastIndexOf('/');
            var last = slash >= 0 ? path[(slash + 1)..] : path;
            return progressiveKeys.Contains(last);
        }

        var frame = calls[^1];
        if (string.IsNullOrEmpty(frame.Name))
            return false;

        foreach (var helper in helpers.Values)
        {
            if (helper.Components.ContainsKey(frame.Name))
            {
                if (frame.KwargName is not null)
                    return progressiveKeys.Contains(frame.KwargName);
                var props = helper.GetComponentProperties(frame.Name)
                    .Where(p => p is not ("checks" or "@checks"))
                    .ToList();
                if (frame.ArgIndex < props.Count)
                    return progressiveKeys.Contains(props[frame.ArgIndex]);
            }
        }
        return false;
    }

    private static bool IsUrlLike(string content)
    {
        var trimmed = content.TrimStart();
        return trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
               trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
               trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasOddTrailingBackslashes(string text)
    {
        var count = 0;
        var idx = text.Length - 1;
        while (idx >= 0 && text[idx] == '\\')
        {
            count++;
            idx--;
        }
        return count % 2 == 1;
    }

    private static char ClosingDelimiter(char openCh) => openCh switch
    {
        '(' => ')',
        '[' => ']',
        '{' => '}',
        _ => ')'
    };

    private static List<JsonObject> MergeSameSurfaceUpdates(List<JsonObject> messages)
    {
        if (messages.Count <= 1)
            return messages;

        var merged = new List<JsonObject>();
        foreach (var msg in messages)
        {
            if (merged.Count > 0 &&
                msg["updateComponents"] is JsonObject curUc &&
                curUc["surfaceId"]?.GetValue<string>() is { } targetId)
            {
                JsonObject? targetList = null;
                if (merged[^1]["updateComponents"] is JsonObject prevUc &&
                    prevUc["surfaceId"]?.GetValue<string>() == targetId)
                {
                    targetList = prevUc;
                }
                else if (merged[^1]["createSurface"] is JsonObject prevCs &&
                         prevCs["components"] is JsonArray &&
                         prevCs["surfaceId"]?.GetValue<string>() == targetId)
                {
                    targetList = prevCs;
                }

                if (targetList is not null)
                {
                    var prevComps = targetList["components"] as JsonArray ?? [];
                    var curComps = curUc["components"] as JsonArray ?? [];
                    var byId = new Dictionary<string, int>(StringComparer.Ordinal);
                    for (int i = 0; i < prevComps.Count; i++)
                    {
                        if (prevComps[i] is JsonObject co && co["id"]?.GetValue<string>() is { } cid)
                            byId[cid] = i;
                    }
                    foreach (var comp in curComps.OfType<JsonObject>())
                    {
                        var cid = comp["id"]?.GetValue<string>() ?? "";
                        if (byId.TryGetValue(cid, out var idx))
                            prevComps[idx] = comp.DeepClone();
                        else
                        {
                            byId[cid] = prevComps.Count;
                            prevComps.Add(comp.DeepClone());
                        }
                    }
                    continue;
                }
            }
            merged.Add(msg);
        }
        return merged;
    }
}
