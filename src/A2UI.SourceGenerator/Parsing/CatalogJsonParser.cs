using System.Globalization;
using System.Text;

namespace A2UI.SourceGenerator.Parsing;

internal enum JsonValKind
{
    Null = 0,
    Boolean = 1,
    Number = 2,
    String = 3,
    Array = 4,
    Object = 5,
}

internal sealed class JsonVal
{
    public static readonly JsonVal Null = new(JsonValKind.Null, null, null, null);
    public static readonly JsonVal True = new(JsonValKind.Boolean, true, null, null);
    public static readonly JsonVal False = new(JsonValKind.Boolean, false, null, null);

    private readonly object? _primitive;
    private readonly List<JsonVal>? _array;
    private readonly List<KeyValuePair<string, JsonVal>>? _objectEntries;
    private readonly Dictionary<string, JsonVal>? _objectMap;

    private JsonVal(
        JsonValKind kind,
        object? primitive,
        List<JsonVal>? array,
        List<KeyValuePair<string, JsonVal>>? objectEntries)
    {
        Kind = kind;
        _primitive = primitive;
        _array = array;
        _objectEntries = objectEntries;
        if (objectEntries is not null)
        {
            _objectMap = new Dictionary<string, JsonVal>(objectEntries.Count, StringComparer.Ordinal);
            foreach (var kv in objectEntries)
            {
                _objectMap[kv.Key] = kv.Value;
            }
        }
    }

    public JsonValKind Kind { get; }

    public string? AsString() => Kind == JsonValKind.String ? (string?)_primitive : null;

    public bool? AsBoolean() => Kind == JsonValKind.Boolean ? (bool?)_primitive : null;

    public string? AsNumberText() => Kind == JsonValKind.Number ? (string?)_primitive : null;

    public IReadOnlyList<JsonVal>? AsArray() => _array;

    public IReadOnlyList<KeyValuePair<string, JsonVal>>? AsObjectEntries() => _objectEntries;

    public bool TryGetProperty(string name, out JsonVal value)
    {
        if (_objectMap is not null && _objectMap.TryGetValue(name, out value!))
        {
            return true;
        }

        value = Null;
        return false;
    }

    public JsonVal? GetPropertyOrNull(string name) =>
        _objectMap is not null && _objectMap.TryGetValue(name, out var value) ? value : null;

    public string? GetStringProperty(string name) =>
        GetPropertyOrNull(name)?.AsString();

    public bool HasProperty(string name) =>
        _objectMap is not null && _objectMap.ContainsKey(name);

    public string ToDisplayString() => Kind switch
    {
        JsonValKind.Null => "null",
        JsonValKind.Boolean => (bool)_primitive! ? "true" : "false",
        JsonValKind.Number => (string)_primitive!,
        JsonValKind.String => "\"" + (string)_primitive! + "\"",
        JsonValKind.Array => "[...]",
        JsonValKind.Object => "{...}",
        _ => string.Empty,
    };

    public static JsonVal CreateString(string value) => new(JsonValKind.String, value, null, null);
    public static JsonVal CreateNumber(string rawText) => new(JsonValKind.Number, rawText, null, null);
    public static JsonVal CreateArray(List<JsonVal> items) => new(JsonValKind.Array, null, items, null);
    public static JsonVal CreateObject(List<KeyValuePair<string, JsonVal>> entries) => new(JsonValKind.Object, null, null, entries);
}

internal sealed class JsonParseException : Exception
{
    public JsonParseException(string message, int line, int column)
        : base($"{message} (line {line}, column {column})")
    {
        Line = line;
        Column = column;
    }

    public int Line { get; }
    public int Column { get; }
}

/// <summary>
/// Zero-dependency RFC 8259 JSON parser tailored for Roslyn source generators on netstandard2.0.
/// Preserves object property order for deterministic code generation.
/// </summary>
internal ref struct CatalogJsonParser
{
    private readonly string _text;
    private int _pos;
    private int _line;
    private int _col;

    private CatalogJsonParser(string text)
    {
        _text = text;
        _pos = 0;
        _line = 1;
        _col = 1;
    }

    public static JsonVal Parse(string json)
    {
        var parser = new CatalogJsonParser(json);
        if (json.Length > 0 && json[0] == '\uFEFF')
        {
            parser._pos = 1;
        }

        parser.SkipWhitespace();
        var value = parser.ParseValue(depth: 0);
        parser.SkipWhitespace();
        if (parser._pos < parser._text.Length)
        {
            throw parser.Error($"Unexpected trailing character '{parser._text[parser._pos]}'.");
        }

        return value;
    }

    private JsonVal ParseValue(int depth)
    {
        if (depth > 128)
        {
            throw Error("Maximum JSON nesting depth exceeded.");
        }

        SkipWhitespace();
        if (_pos >= _text.Length)
        {
            throw Error("Unexpected end of JSON input.");
        }

        var ch = _text[_pos];
        return ch switch
        {
            '{' => ParseObject(depth + 1),
            '[' => ParseArray(depth + 1),
            '"' => JsonVal.CreateString(ParseString()),
            't' => ParseLiteral("true", JsonVal.True),
            'f' => ParseLiteral("false", JsonVal.False),
            'n' => ParseLiteral("null", JsonVal.Null),
            '-' or (>= '0' and <= '9') => ParseNumber(),
            _ => throw Error($"Unexpected character '{ch}'."),
        };
    }

    private JsonVal ParseObject(int depth)
    {
        Expect('{');
        SkipWhitespace();

        var entries = new List<KeyValuePair<string, JsonVal>>();
        if (Peek() == '}')
        {
            Advance();
            return JsonVal.CreateObject(entries);
        }

        while (true)
        {
            SkipWhitespace();
            if (Peek() != '"')
            {
                throw Error("Expected string property name in JSON object.");
            }

            var key = ParseString();
            SkipWhitespace();
            Expect(':');
            var value = ParseValue(depth);
            entries.Add(new KeyValuePair<string, JsonVal>(key, value));

            SkipWhitespace();
            var next = Peek();
            if (next == ',')
            {
                Advance();
                continue;
            }

            if (next == '}')
            {
                Advance();
                return JsonVal.CreateObject(entries);
            }

            throw Error("Expected ',' or '}' in JSON object.");
        }
    }

    private JsonVal ParseArray(int depth)
    {
        Expect('[');
        SkipWhitespace();

        var items = new List<JsonVal>();
        if (Peek() == ']')
        {
            Advance();
            return JsonVal.CreateArray(items);
        }

        while (true)
        {
            items.Add(ParseValue(depth));
            SkipWhitespace();
            var next = Peek();
            if (next == ',')
            {
                Advance();
                continue;
            }

            if (next == ']')
            {
                Advance();
                return JsonVal.CreateArray(items);
            }

            throw Error("Expected ',' or ']' in JSON array.");
        }
    }

    private string ParseString()
    {
        Expect('"');
        var sb = new StringBuilder();
        while (_pos < _text.Length)
        {
            var ch = Advance();
            if (ch == '"')
            {
                return sb.ToString();
            }

            if (ch == '\\')
            {
                if (_pos >= _text.Length)
                {
                    throw Error("Unterminated escape sequence in string.");
                }

                var esc = Advance();
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        sb.Append(ParseUnicodeEscape());
                        break;
                    default:
                        throw Error($"Invalid escape character '\\{esc}'.");
                }
            }
            else if (ch < 0x20)
            {
                throw Error($"Unescaped control character U+{(int)ch:X4} in string.");
            }
            else
            {
                sb.Append(ch);
            }
        }

        throw Error("Unterminated string literal.");
    }

    private char ParseUnicodeEscape()
    {
        if (_pos + 4 > _text.Length)
        {
            throw Error("Incomplete \\uXXXX escape sequence.");
        }

        var hex = _text.Substring(_pos, 4);
        if (!ushort.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var codeUnit))
        {
            throw Error($"Invalid hex digits '{hex}' in \\uXXXX escape sequence.");
        }

        for (var i = 0; i < 4; i++)
        {
            Advance();
        }

        return (char)codeUnit;
    }

    private JsonVal ParseNumber()
    {
        var start = _pos;
        if (Peek() == '-')
        {
            Advance();
        }

        if (Peek() == '0')
        {
            Advance();
        }
        else if (IsDigit(Peek()))
        {
            while (IsDigit(Peek()))
            {
                Advance();
            }
        }
        else
        {
            throw Error("Invalid number literal.");
        }

        if (Peek() == '.')
        {
            Advance();
            if (!IsDigit(Peek()))
            {
                throw Error("Expected digit after decimal point in number.");
            }

            while (IsDigit(Peek()))
            {
                Advance();
            }
        }

        if (Peek() is 'e' or 'E')
        {
            Advance();
            if (Peek() is '+' or '-')
            {
                Advance();
            }

            if (!IsDigit(Peek()))
            {
                throw Error("Expected digit in number exponent.");
            }

            while (IsDigit(Peek()))
            {
                Advance();
            }
        }

        return JsonVal.CreateNumber(_text.Substring(start, _pos - start));
    }

    private JsonVal ParseLiteral(string expected, JsonVal result)
    {
        for (var i = 0; i < expected.Length; i++)
        {
            if (_pos >= _text.Length || _text[_pos] != expected[i])
            {
                throw Error($"Expected literal '{expected}'.");
            }

            Advance();
        }

        return result;
    }

    private void SkipWhitespace()
    {
        while (_pos < _text.Length)
        {
            var ch = _text[_pos];
            if (ch is ' ' or '\t' or '\r' or '\n')
            {
                Advance();
            }
            else
            {
                break;
            }
        }
    }

    private char Peek() => _pos < _text.Length ? _text[_pos] : '\0';

    private void Expect(char expected)
    {
        if (_pos >= _text.Length || _text[_pos] != expected)
        {
            throw Error($"Expected '{expected}'.");
        }

        Advance();
    }

    private char Advance()
    {
        var ch = _text[_pos++];
        if (ch == '\n')
        {
            _line++;
            _col = 1;
        }
        else
        {
            _col++;
        }

        return ch;
    }

    private static bool IsDigit(char ch) => ch is >= '0' and <= '9';

    private JsonParseException Error(string message) => new(message, _line, _col);
}
