using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace A2ui.AgentSdk.InferenceFormats.DirectJson;

internal sealed class DirectJsonReadState
{
    public Dictionary<int, (JsonNode Value, int End)> Closed { get; } = new();
    public Dictionary<int, (List<JsonNode?> Items, int Resume)> Open { get; } = new();
    public (List<(JsonNode? Message, bool Closed)> Messages, int Resume)? Messages { get; set; }
}

internal sealed class PartialReadCache
{
    public DirectJsonReadState Plain { get; } = new();
    public DirectJsonReadState Straight { get; } = new();
    public bool Complete { get; set; }
}

/// <summary>
/// Tolerant complete and partial recursive-descent JSON reader for LLM Direct JSON output.
/// Ports the Python reference <c>json_reader.py</c> semantics: trailing commas, curly quotes fallback,
/// newline stripping in keys/identifiers, newline preservation in prose strings, and progressive healing.
/// </summary>
internal static partial class DirectJsonJsonReader
{
    private static readonly string[] UrlPrefixes = ["http://", "https://", "data:"];

    private static readonly HashSet<string> NewlineStrippedKeys = new(StringComparer.Ordinal)
    {
        "id",
        "component",
        "child",
        "surfaceId",
        "catalogId",
        "@catalogId",
        "componentId",
    };

    [GeneratedRegex(@"^-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?$", RegexOptions.Compiled)]
    private static partial Regex NumberRegex();

    public static JsonNode? ReadJson(string text)
    {
        try
        {
            return new Reader(text, null).Document();
        }
        catch (FormatException)
        {
            var straight = StraightenQuotes(text);
            if (straight == text)
                throw;
            return new Reader(straight, null).Document();
        }
    }

    public static List<(JsonNode? Envelope, bool Closed)> ReadPartialMessageItems(
        string text,
        IReadOnlySet<string> progressiveKeys,
        IReadOnlySet<string> wholeItemKeys,
        PartialReadCache? cache = null,
        int start = 0,
        int? end = null)
    {
        var limit = end ?? text.Length;
        if (cache is not null)
            cache.Complete = false;

        try
        {
            var reader = new Reader(text, progressiveKeys, wholeItemKeys, cache?.Plain, start, limit);
            var items = reader.MessageItems();
            if (cache is not null)
                cache.Complete = reader.Complete;
            return items;
        }
        catch (FormatException)
        {
            var straight = StraightenQuotes(text);
            if (straight == text)
                return [];
            try
            {
                var reader = new Reader(straight, progressiveKeys, wholeItemKeys, cache?.Straight, start, limit);
                var items = reader.MessageItems();
                if (cache is not null)
                    cache.Complete = reader.Complete;
                return items;
            }
            catch (FormatException)
            {
                return [];
            }
        }
    }

    private static string StraightenQuotes(string text) =>
        text.Replace('\u201c', '"')
            .Replace('\u201d', '"')
            .Replace('\u2018', '\'')
            .Replace('\u2019', '\'');

    private sealed class UnfinishedException : Exception;

    private sealed class Reader
    {
        private readonly string _text;
        private readonly IReadOnlySet<string>? _progressiveKeys;
        private readonly IReadOnlySet<string> _wholeItemKeys;
        private readonly DirectJsonReadState? _state;
        private int _i;
        private readonly int _limit;
        private bool _cut;
        private bool _inDataModel;

        public bool Complete { get; private set; }

        private bool Partial => _progressiveKeys is not null;
        private bool AtEnd => _i >= _limit;

        public Reader(
            string text,
            IReadOnlySet<string>? progressiveKeys,
            IReadOnlySet<string>? wholeItemKeys = null,
            DirectJsonReadState? state = null,
            int start = 0,
            int? end = null)
        {
            _text = text;
            _progressiveKeys = progressiveKeys;
            _wholeItemKeys = wholeItemKeys ?? new HashSet<string>(StringComparer.Ordinal);
            _state = state;
            _i = start;
            _limit = end ?? text.Length;
        }

        public JsonNode? Document()
        {
            SkipSpace();
            var value = ReadValue(healable: false);
            SkipSpace();
            if (!AtEnd)
                Fail("unexpected text after the JSON value");
            return value;
        }

        public List<(JsonNode? Envelope, bool Closed)> MessageItems()
        {
            SkipSpace();
            if (AtEnd)
                return [];

            if (_text[_i] != '[')
            {
                try
                {
                    _cut = false;
                    var message = ReadValue(healable: false);
                    var closed = !_cut;
                    SkipSpace();
                    if (!AtEnd)
                        Fail("unexpected text after the JSON value");
                    Complete = closed;
                    return [(message, closed)];
                }
                catch (UnfinishedException)
                {
                    return [];
                }
            }

            _i++;
            var messages = new List<(JsonNode? Message, bool Closed)>();
            List<(JsonNode? Message, bool Closed)>? cachedList = null;
            var alreadyCached = 0;
            var closedCount = 0;
            var resume = _i;
            var afterItem = false;

            if (_state?.Messages is { } cachedMsgs)
            {
                cachedList = cachedMsgs.Messages;
                alreadyCached = cachedList.Count;
                messages = new List<(JsonNode? Message, bool Closed)>(cachedList);
                closedCount = alreadyCached;
                resume = cachedMsgs.Resume;
                _i = resume;
                afterItem = alreadyCached > 0;
            }

            List<(JsonNode? Message, bool Closed)> SoFar()
            {
                if (_state is not null)
                {
                    var snapshot = cachedList ?? new List<(JsonNode? Message, bool Closed)>(closedCount);
                    for (int k = alreadyCached; k < closedCount && k < messages.Count; k++)
                    {
                        snapshot.Add((messages[k].Message?.DeepClone(), messages[k].Closed));
                    }
                    _state.Messages = (snapshot, resume);
                }
                return messages;
            }

            while (true)
            {
                if (afterItem)
                {
                    SkipSpace();
                    if (AtEnd)
                        return SoFar();
                    if (_text[_i] == ',')
                        _i++;
                    else if (_text[_i] != ']')
                        Fail("expected ',' or ']'");
                }
                afterItem = true;
                SkipSpace();
                if (AtEnd)
                    return SoFar();
                if (_text[_i] == ']')
                {
                    _i++;
                    SkipSpace();
                    if (!AtEnd)
                        Fail("unexpected text after the JSON value");
                    Complete = true;
                    return messages;
                }

                JsonNode? message;
                try
                {
                    _cut = false;
                    message = ReadValue(healable: false);
                }
                catch (UnfinishedException)
                {
                    return SoFar();
                }

                var closed = !_cut;
                messages.Add((message, closed));
                if (closed)
                {
                    closedCount = messages.Count;
                    resume = _i;
                }
            }
        }

        private JsonNode? ReadValue(bool healable, bool stripNewlines = false)
        {
            if (AtEnd)
                End();
            var c = _text[_i];
            if (c == '{')
                return ReadObject();
            if (c == '[')
                return ReadArray();
            if (c == '"')
                return JsonValue.Create(ReadString(healable, stripNewlines));
            if (c == '-' || c is >= '0' and <= '9')
                return ReadNumber();

            if (MatchesLiteral("true", out var boolNode) || MatchesLiteral("false", out boolNode))
                return boolNode;
            if (MatchesLiteral("null", out _))
                return null;

            Fail($"unexpected character '{c}'");
            return null;
        }

        private bool MatchesLiteral(string word, out JsonNode? node)
        {
            if (_i + word.Length <= _limit &&
                string.Compare(_text, _i, word, 0, word.Length, StringComparison.Ordinal) == 0)
            {
                _i += word.Length;
                node = word switch
                {
                    "true" => JsonValue.Create(true),
                    "false" => JsonValue.Create(false),
                    _ => null,
                };
                return true;
            }

            var remaining = _limit - _i;
            if (Partial && remaining > 0 && remaining < word.Length &&
                string.Compare(_text, _i, word, 0, remaining, StringComparison.Ordinal) == 0)
            {
                End();
            }

            node = null;
            return false;
        }

        private JsonObject ReadObject(string? parentKey = null) =>
            (JsonObject)ClosedOr(() => ReadObjectCore(parentKey));

        private T ClosedOr<T>(Func<T> read) where T : JsonNode
        {
            if (_state is null)
                return read();

            var start = _i;
            if (_state.Closed.TryGetValue(start, out var cached))
            {
                _i = cached.End;
                return (T)cached.Value.DeepClone();
            }

            var cutBefore = _cut;
            _cut = false;
            var value = read();
            if (!_cut)
                _state.Closed[start] = (value.DeepClone(), _i);
            _cut = cutBefore || _cut;
            return value;
        }

        private JsonObject ReadObjectCore(string? parentKey)
        {
            _i++;
            var obj = new JsonObject();
            while (true)
            {
                SkipSpace();
                if (AtEnd)
                    return Healed(obj);
                if (_text[_i] == '}')
                {
                    _i++;
                    return obj;
                }
                if (_text[_i] != '"')
                    Fail("expected a key");

                var key = ReadString(healable: false, stripNewlines: !_inDataModel);
                SkipSpace();
                if (AtEnd)
                    End();
                if (_text[_i] != ':')
                    Fail($"expected ':' after key '{key}'");
                _i++;
                SkipSpace();

                var isDataValue = !_inDataModel &&
                    ((parentKey == "updateDataModel" && key == "value") ||
                     (parentKey == "createSurface" && key == "dataModel"));
                if (isDataValue)
                    _inDataModel = true;
                try
                {
                    if (!AtEnd && _text[_i] == '[')
                    {
                        obj[key] = ReadArray(
                            wholeItems: Partial && _wholeItemKeys.Contains(key),
                            stripItemNewlines: key == "children" && !_inDataModel);
                    }
                    else if (!AtEnd && _text[_i] == '{')
                    {
                        obj[key] = ReadObject(parentKey: key);
                    }
                    else
                    {
                        var healableVal = _progressiveKeys is not null && _progressiveKeys.Contains(key);
                        obj[key] = ReadValue(
                            healable: healableVal,
                            stripNewlines: NewlineStrippedKeys.Contains(key) && !_inDataModel);
                    }
                }
                finally
                {
                    if (isDataValue)
                        _inDataModel = false;
                }

                SkipSpace();
                if (AtEnd)
                    return Healed(obj);
                if (_text[_i] == ',')
                    _i++;
                else if (_text[_i] != '}')
                    Fail("expected ',' or '}'");
            }
        }

        private JsonArray ReadArray(bool wholeItems = false, bool stripItemNewlines = false) =>
            (JsonArray)ClosedOr(() => ReadArrayCore(wholeItems, stripItemNewlines));

        private JsonArray ReadArrayCore(bool wholeItems, bool stripItemNewlines)
        {
            var start = _i;
            _i++;
            var arr = new JsonArray();
            var closedCount = 0;
            var resume = _i;
            var afterItem = false;

            List<JsonNode?>? cachedItems = null;
            var alreadyCached = 0;
            if (_state is not null && _state.Open.TryGetValue(start, out var cachedOpen))
            {
                cachedItems = cachedOpen.Items;
                alreadyCached = cachedItems.Count;
                foreach (var it in cachedItems)
                    arr.Add(it?.DeepClone());
                resume = cachedOpen.Resume;
                closedCount = arr.Count;
                _i = resume;
                afterItem = arr.Count > 0;
            }

            JsonArray HealedArray()
            {
                if (_state is not null)
                {
                    var items = cachedItems ?? new List<JsonNode?>(closedCount);
                    for (int k = alreadyCached; k < closedCount && k < arr.Count; k++)
                        items.Add(arr[k]?.DeepClone());
                    _state.Open[start] = (items, resume);
                }
                return Healed(arr);
            }

            while (true)
            {
                if (afterItem)
                {
                    SkipSpace();
                    if (AtEnd)
                        return HealedArray();
                    if (_text[_i] == ',')
                        _i++;
                    else if (_text[_i] != ']')
                        Fail("expected ',' or ']'");
                }
                afterItem = true;
                SkipSpace();
                if (AtEnd)
                    return HealedArray();
                if (_text[_i] == ']')
                {
                    _i++;
                    _state?.Open.Remove(start);
                    return arr;
                }

                var cutBefore = _cut;
                _cut = false;
                JsonNode? item;
                if (wholeItems)
                {
                    try
                    {
                        item = ReadValue(healable: false, stripNewlines: stripItemNewlines);
                    }
                    catch (UnfinishedException)
                    {
                        return HealedArray();
                    }
                    if (_cut)
                        return HealedArray();
                }
                else
                {
                    item = ReadValue(healable: false, stripNewlines: stripItemNewlines);
                }

                arr.Add(item);
                if (_cut)
                    continue;
                _cut = cutBefore;
                closedCount = arr.Count;
                resume = _i;
            }
        }

        private T Healed<T>(T value)
        {
            if (!Partial)
                End();
            _cut = true;
            return value;
        }

        private string ReadString(bool healable, bool stripNewlines)
        {
            _i++;
            var sb = new StringBuilder();
            var n = _limit;
            while (!AtEnd)
            {
                var c = _text[_i];
                if (c == '"')
                {
                    _i++;
                    return sb.ToString();
                }

                if (c != '\\')
                {
                    if (stripNewlines && c is '\r' or '\n')
                    {
                        _i++;
                        continue;
                    }

                    var runStart = _i;
                    if (stripNewlines)
                    {
                        while (_i < n && _text[_i] is not ('"' or '\\' or '\r' or '\n'))
                            _i++;
                    }
                    else
                    {
                        while (_i < n && _text[_i] is not ('"' or '\\'))
                            _i++;
                    }
                    sb.Append(_text, runStart, _i - runStart);
                    continue;
                }

                if (_i + 1 >= n)
                {
                    _i = n;
                    break;
                }

                var escaped = _text[_i + 1];
                switch (escaped)
                {
                    case '"':
                    case '\\':
                    case '/':
                        sb.Append(escaped);
                        break;
                    case 'b':
                        sb.Append('\b');
                        break;
                    case 'f':
                        sb.Append('\f');
                        break;
                    case 'n':
                        sb.Append('\n');
                        break;
                    case 'r':
                        sb.Append('\r');
                        break;
                    case 't':
                        sb.Append('\t');
                        break;
                    case 'u':
                        if (_i + 6 > n)
                        {
                            _i = n;
                            continue;
                        }
                        var hexStr = _text.Substring(_i + 2, 4);
                        if (!int.TryParse(hexStr, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
                        {
                            Fail("invalid unicode escape");
                        }
                        if (code is >= 0xD800 and <= 0xDBFF)
                        {
                            if (_i + 12 > n)
                            {
                                var tail = _text[(_i + 6)..n];
                                if (Partial && (tail == "" || "\\u".StartsWith(tail, StringComparison.Ordinal)))
                                {
                                    _i = n;
                                    continue;
                                }
                            }
                            if (_i + 12 <= n && _text[_i + 6] == '\\' && _text[_i + 7] == 'u')
                            {
                                var lowHex = _text.Substring(_i + 8, 4);
                                if (!int.TryParse(lowHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var low))
                                    Fail("invalid unicode escape");
                                if (low is >= 0xDC00 and <= 0xDFFF)
                                {
                                    var codePoint = 0x10000 + ((code - 0xD800) << 10) + (low - 0xDC00);
                                    sb.Append(char.ConvertFromUtf32(codePoint));
                                    _i += 12;
                                    continue;
                                }
                            }
                        }
                        sb.Append((char)code);
                        _i += 6;
                        continue;
                    default:
                        Fail($"invalid escape '\\{escaped}'");
                        break;
                }
                _i += 2;
            }

            if (healable && Partial)
            {
                var value = sb.ToString();
                if (!UrlPrefixes.Any(p => value.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                {
                    _cut = true;
                    return value;
                }
            }

            End();
            return "";
        }

        private JsonNode ReadNumber()
        {
            var start = _i;
            if (_text[_i] == '-')
                _i++;
            while (!AtEnd && ((_text[_i] is >= '0' and <= '9') || _text[_i] is '+' or '-' or '.' or 'e' or 'E'))
                _i++;
            if (AtEnd && Partial)
                End();
            var literal = _text[start.._i];
            if (!NumberRegex().IsMatch(literal))
                Fail($"invalid number '{literal}'");

            if (literal.Contains('.') || literal.Contains('e') || literal.Contains('E'))
            {
                if (!double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ||
                    double.IsInfinity(d) || double.IsNaN(d))
                {
                    Fail($"invalid number '{literal}'");
                }
                return JsonValue.Create(d);
            }

            if (long.TryParse(literal, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l))
                return JsonValue.Create(l);
            if (double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out var dbl))
                return JsonValue.Create(dbl);

            Fail($"invalid number '{literal}'");
            return JsonValue.Create(0);
        }

        private void SkipSpace()
        {
            while (!AtEnd && _text[_i] is ' ' or '\t' or '\n' or '\r')
                _i++;
        }

        private void End()
        {
            if (Partial)
                throw new UnfinishedException();
            Fail("unexpected end of the JSON text");
        }

        private void Fail(string reason) =>
            throw new FormatException($"Invalid JSON at {_i}: {reason}");
    }
}
