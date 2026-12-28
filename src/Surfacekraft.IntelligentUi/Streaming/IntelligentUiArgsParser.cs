using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// AOT-safe incremental streaming JSON parser for <c>generateSandboxedUi</c> tool-call arguments.
/// Mirrors CopilotKit's <c>ArgsParser</c> (<c>@copilotkit/shared</c>), emitting transport-neutral
/// <see cref="IntelligentUiDelta"/> mutations as parameters complete and flushing <c>html</c>
/// string chunks incrementally as tokens arrive.
/// </summary>
public sealed class IntelligentUiArgsParser
{
    private enum ContainerKind
    {
        Object,
        Array,
    }

    private enum ParseState
    {
        ExpectValue,
        ExpectKeyOrObjectEnd,
        ExpectKey,
        ExpectColon,
        ExpectCommaOrEnd,
        InString,
        InPrimitive,
        Done,
    }

    private readonly Stack<ContainerKind> _containers = new();
    private readonly StringBuilder _stringBuffer = new();
    private readonly StringBuilder _primitiveBuffer = new();
    private readonly List<string> _placeholderMessages = [];
    private readonly List<string> _jsExpressions = [];
    private readonly List<string> _libraries = [];

    private ParseState _state = ParseState.ExpectValue;
    private bool _readingKey;
    private bool _inEscape;
    private int _unicodeDigitsRemaining;
    private int _unicodeAccumulator;

    private string? _currentKey;
    private string? _currentArrayKey;
    private bool _streamingHtmlKey;
    private int _htmlEmittedLength;
    private bool _htmlArrayEmitted;
    private bool _snapshotEmitted;
    private bool _completed;

    private string? _title;
    private string? _summary;
    private bool _hasLibraries;
    private double? _initialHeight;
    private bool _hasPlaceholderMessages;
    private string? _css;
    private string? _html;
    private string? _jsFunctions;
    private bool _hasJsExpressions;

    /// <summary>Initializes a new <see cref="IntelligentUiArgsParser"/> for <paramref name="toolCallId"/>.</summary>
    public IntelligentUiArgsParser(string toolCallId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolCallId);

        ToolCallId = toolCallId;
        MessageId = IntelligentUiConstants.FormatActivityMessageId(toolCallId);
    }

    /// <summary>Gets the tool call ID associated with this parser.</summary>
    public string ToolCallId { get; }

    /// <summary>Gets the canonical AG-UI activity message ID (<c>{toolCallId}-activity</c>).</summary>
    public string MessageId { get; }

    /// <summary>Gets a value indicating whether an initial <c>ACTIVITY_SNAPSHOT</c> has been emitted.</summary>
    public bool SnapshotEmitted => _snapshotEmitted;

    /// <summary>Gets a value indicating whether any malformed JSON syntax was encountered and recovered from.</summary>
    public bool HasParseWarning { get; private set; }

    /// <summary>Gets a snapshot of the parsed <see cref="IntelligentUiPayload"/> accumulated so far.</summary>
    public IntelligentUiPayload BuildPayloadSnapshot() => new()
    {
        Title = _title,
        Summary = _summary,
        Libraries = _hasLibraries ? [.. _libraries] : null,
        InitialHeight = _initialHeight,
        PlaceholderMessages = _hasPlaceholderMessages ? [.. _placeholderMessages] : null,
        Css = _css,
        Html = _html ?? (_streamingHtmlKey && _stringBuffer.Length > 0 ? _stringBuffer.ToString() : null),
        JsFunctions = _jsFunctions,
        JsExpressions = _hasJsExpressions ? [.. _jsExpressions] : null,
    };

    /// <summary>
    /// Feeds the next streamed JSON argument fragment and returns any <see cref="IntelligentUiDelta"/> mutations ready for emission.
    /// </summary>
    public IReadOnlyList<IntelligentUiDelta> Write(string? chunk)
    {
        if (string.IsNullOrEmpty(chunk) || _completed)
        {
            return [];
        }

        var emitted = new List<IntelligentUiDelta>();
        var span = chunk.AsSpan();

        for (var i = 0; i < span.Length; i++)
        {
            var c = span[i];
            if (_state == ParseState.Done)
            {
                break;
            }

            if (_state == ParseState.InString)
            {
                ProcessStringChar(c, emitted);
                continue;
            }

            if (_state == ParseState.InPrimitive)
            {
                if (IsPrimitiveTerminator(c))
                {
                    FinalizePrimitive(emitted);
                    // Fall through to process the terminating structural/whitespace character.
                }
                else
                {
                    _primitiveBuffer.Append(c);
                    continue;
                }
            }

            if (char.IsWhiteSpace(c))
            {
                continue;
            }

            ProcessStructuralChar(c, emitted);
        }

        if (_streamingHtmlKey && _state == ParseState.InString)
        {
            FlushHtmlChunks(emitted, isFinal: false);
        }

        return emitted;
    }

    /// <summary>
    /// Finalizes parsing (for example, on <c>TOOL_CALL_END</c>) and emits <see cref="IntelligentUiDeltaKind.Complete"/>
    /// if a snapshot was opened.
    /// </summary>
    public IReadOnlyList<IntelligentUiDelta> Complete()
    {
        if (_completed)
        {
            return [];
        }

        var emitted = new List<IntelligentUiDelta>();

        if (_state == ParseState.InPrimitive && _primitiveBuffer.Length > 0)
        {
            FinalizePrimitive(emitted);
        }

        if (_streamingHtmlKey)
        {
            FlushHtmlChunks(emitted, isFinal: true);
            _streamingHtmlKey = false;
        }

        _completed = true;

        if (_snapshotEmitted)
        {
            emitted.Add(new IntelligentUiDelta(ToolCallId, MessageId, IntelligentUiDeltaKind.Complete, Generating: false));
        }

        return emitted;
    }

    private void ProcessStructuralChar(char c, List<IntelligentUiDelta> emitted)
    {
        switch (_state)
        {
            case ParseState.ExpectValue:
                switch (c)
                {
                    case '{':
                        _containers.Push(ContainerKind.Object);
                        _state = ParseState.ExpectKeyOrObjectEnd;
                        break;

                    case '[':
                        OnOpenArray(emitted);
                        _containers.Push(ContainerKind.Array);
                        _state = ParseState.ExpectValue;
                        break;

                    case ']':
                        // Empty array "[]"
                        if (_containers.Count > 0 && _containers.Peek() == ContainerKind.Array)
                        {
                            CloseCurrentContainer(emitted);
                        }
                        else
                        {
                            HasParseWarning = true;
                        }
                        break;

                    case '"':
                        BeginString(isKey: false);
                        break;

                    default:
                        if (IsPrimitiveStart(c))
                        {
                            _primitiveBuffer.Clear();
                            _primitiveBuffer.Append(c);
                            _state = ParseState.InPrimitive;
                        }
                        else
                        {
                            HasParseWarning = true;
                        }
                        break;
                }
                break;

            case ParseState.ExpectKeyOrObjectEnd:
                if (c == '}')
                {
                    CloseCurrentContainer(emitted);
                }
                else if (c == '"')
                {
                    BeginString(isKey: true);
                }
                else
                {
                    HasParseWarning = true;
                }
                break;

            case ParseState.ExpectKey:
                if (c == '"')
                {
                    BeginString(isKey: true);
                }
                else if (c == '}')
                {
                    // Tolerate trailing comma before '}'
                    HasParseWarning = true;
                    CloseCurrentContainer(emitted);
                }
                else
                {
                    HasParseWarning = true;
                }
                break;

            case ParseState.ExpectColon:
                if (c == ':')
                {
                    _state = ParseState.ExpectValue;
                }
                else
                {
                    HasParseWarning = true;
                }
                break;

            case ParseState.ExpectCommaOrEnd:
                if (c == ',')
                {
                    if (_containers.Count == 0)
                    {
                        HasParseWarning = true;
                        _state = ParseState.Done;
                    }
                    else
                    {
                        _state = _containers.Peek() == ContainerKind.Object
                            ? ParseState.ExpectKey
                            : ParseState.ExpectValue;
                    }
                }
                else if (c == '}' && _containers.Count > 0 && _containers.Peek() == ContainerKind.Object)
                {
                    CloseCurrentContainer(emitted);
                }
                else if (c == ']' && _containers.Count > 0 && _containers.Peek() == ContainerKind.Array)
                {
                    CloseCurrentContainer(emitted);
                }
                else
                {
                    HasParseWarning = true;
                }
                break;
        }
    }

    private void BeginString(bool isKey)
    {
        _readingKey = isKey;
        _stringBuffer.Clear();
        _inEscape = false;
        _unicodeDigitsRemaining = 0;
        _unicodeAccumulator = 0;
        _state = ParseState.InString;

        if (!isKey && _containers.Count == 1 && _containers.Peek() == ContainerKind.Object && _currentKey == "html")
        {
            _streamingHtmlKey = true;
            _htmlEmittedLength = 0;
            _htmlArrayEmitted = false;
        }
    }

    private void ProcessStringChar(char c, List<IntelligentUiDelta> emitted)
    {
        if (_unicodeDigitsRemaining > 0)
        {
            var hex = HexValue(c);
            if (hex < 0)
            {
                HasParseWarning = true;
                _unicodeDigitsRemaining = 0;
                _stringBuffer.Append(c);
                return;
            }

            _unicodeAccumulator = (_unicodeAccumulator << 4) | hex;
            _unicodeDigitsRemaining--;
            if (_unicodeDigitsRemaining == 0)
            {
                _stringBuffer.Append((char)_unicodeAccumulator);
            }

            return;
        }

        if (_inEscape)
        {
            _inEscape = false;
            switch (c)
            {
                case '"': _stringBuffer.Append('"'); break;
                case '\\': _stringBuffer.Append('\\'); break;
                case '/': _stringBuffer.Append('/'); break;
                case 'b': _stringBuffer.Append('\b'); break;
                case 'f': _stringBuffer.Append('\f'); break;
                case 'n': _stringBuffer.Append('\n'); break;
                case 'r': _stringBuffer.Append('\r'); break;
                case 't': _stringBuffer.Append('\t'); break;
                case 'u':
                    _unicodeDigitsRemaining = 4;
                    _unicodeAccumulator = 0;
                    break;
                default:
                    HasParseWarning = true;
                    _stringBuffer.Append(c);
                    break;
            }

            return;
        }

        if (c == '\\')
        {
            _inEscape = true;
            return;
        }

        if (c == '"')
        {
            FinishString(emitted);
            return;
        }

        _stringBuffer.Append(c);
    }

    private void FinishString(List<IntelligentUiDelta> emitted)
    {
        if (_readingKey)
        {
            if (_containers.Count == 1 && _containers.Peek() == ContainerKind.Object)
            {
                _currentKey = _stringBuffer.ToString();
            }

            _state = ParseState.ExpectColon;
            return;
        }

        if (_streamingHtmlKey)
        {
            FlushHtmlChunks(emitted, isFinal: true);
            _html = _stringBuffer.ToString();
            EmitParamDelta(emitted, "htmlComplete", JsonValue.Create(true)!);
            _streamingHtmlKey = false;
            _state = ParseState.ExpectCommaOrEnd;
            return;
        }

        var value = _stringBuffer.ToString();
        OnScalarValue(value, numericValue: null, isNull: false, emitted);
        _state = _containers.Count == 0 ? ParseState.Done : ParseState.ExpectCommaOrEnd;
    }

    private void FinalizePrimitive(List<IntelligentUiDelta> emitted)
    {
        var raw = _primitiveBuffer.ToString();
        _primitiveBuffer.Clear();

        if (string.Equals(raw, "null", StringComparison.Ordinal))
        {
            OnScalarValue(stringValue: null, numericValue: null, isNull: true, emitted);
        }
        else if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var num) &&
                 double.IsFinite(num))
        {
            OnScalarValue(stringValue: raw, numericValue: num, isNull: false, emitted);
        }
        else if (string.Equals(raw, "true", StringComparison.Ordinal) ||
                 string.Equals(raw, "false", StringComparison.Ordinal))
        {
            OnScalarValue(stringValue: raw, numericValue: null, isNull: false, emitted);
        }
        else
        {
            HasParseWarning = true;
        }

        _state = _containers.Count == 0 ? ParseState.Done : ParseState.ExpectCommaOrEnd;
    }

    private void OnOpenArray(List<IntelligentUiDelta> emitted)
    {
        if (_containers.Count == 1 && _containers.Peek() == ContainerKind.Object && _currentKey is not null)
        {
            if (_currentKey is "jsExpressions" or "placeholderMessages" or "libraries")
            {
                _currentArrayKey = _currentKey;
                if (_currentKey == "jsExpressions")
                {
                    _hasJsExpressions = true;
                    _jsExpressions.Clear();
                }
                else if (_currentKey == "placeholderMessages")
                {
                    _hasPlaceholderMessages = true;
                    _placeholderMessages.Clear();
                }
                else
                {
                    _hasLibraries = true;
                    _libraries.Clear();
                }

                EmitParamDelta(emitted, _currentKey, new JsonArray());
            }
        }
    }

    private void CloseCurrentContainer(List<IntelligentUiDelta> emitted)
    {
        var closed = _containers.Pop();
        if (closed == ContainerKind.Array && _containers.Count == 1 && _currentArrayKey is not null)
        {
            if (_currentArrayKey == "jsExpressions")
            {
                EmitParamDelta(emitted, "jsExpressionsComplete", JsonValue.Create(true)!);
            }

            _currentArrayKey = null;
        }

        _state = _containers.Count == 0 ? ParseState.Done : ParseState.ExpectCommaOrEnd;
    }

    private void OnScalarValue(
        string? stringValue,
        double? numericValue,
        bool isNull,
        List<IntelligentUiDelta> emitted)
    {
        // Top-level array items: placeholderMessages or jsExpressions
        if (_containers.Count == 2 && _containers.Peek() == ContainerKind.Array && _currentArrayKey is not null)
        {
            if (isNull || stringValue is null)
            {
                return;
            }

            if (_currentArrayKey == "jsExpressions")
            {
                _jsExpressions.Add(stringValue);
            }
            else if (_currentArrayKey == "placeholderMessages")
            {
                _placeholderMessages.Add(stringValue);
            }
            else if (_currentArrayKey == "libraries")
            {
                _libraries.Add(stringValue);
            }

            EmitArrayItemDelta(emitted, _currentArrayKey, stringValue);
            return;
        }

        // Top-level object properties
        if (_containers.Count != 1 || _containers.Peek() != ContainerKind.Object || _currentKey is null)
        {
            return;
        }

        switch (_currentKey)
        {
            case "title":
                if (!isNull && stringValue is not null)
                {
                    _title = stringValue;
                    EmitParamDelta(emitted, "title", JsonValue.Create(stringValue)!);
                }
                break;

            case "summary":
                if (!isNull && stringValue is not null)
                {
                    _summary = stringValue;
                    EmitParamDelta(emitted, "summary", JsonValue.Create(stringValue)!);
                }
                break;

            case "initialHeight":
                if (!isNull && numericValue is { } height && double.IsFinite(height))
                {
                    _initialHeight = height;
                    if (_snapshotEmitted)
                    {
                        EmitParamDelta(emitted, "initialHeight", JsonValue.Create(height)!);
                    }
                    else
                    {
                        EmitSnapshot(emitted);
                    }
                }
                break;

            case "css":
                if (!isNull && stringValue is not null)
                {
                    _css = stringValue;
                    EmitParamDelta(emitted, "css", JsonValue.Create(stringValue)!);
                    EmitParamDelta(emitted, "cssComplete", JsonValue.Create(true)!);
                }
                break;

            case "jsFunctions":
                if (!isNull && stringValue is not null)
                {
                    _jsFunctions = stringValue;
                    EmitParamDelta(emitted, "jsFunctions", JsonValue.Create(stringValue)!);
                    EmitParamDelta(emitted, "jsFunctionsComplete", JsonValue.Create(true)!);
                }
                break;

            case "html":
                // Non-string (e.g. null) html value
                if (isNull)
                {
                    _html = null;
                    EmitParamDelta(emitted, "htmlComplete", JsonValue.Create(true)!);
                }
                break;
        }
    }

    private void FlushHtmlChunks(List<IntelligentUiDelta> emitted, bool isFinal)
    {
        var available = _stringBuffer.Length - _htmlEmittedLength;
        if (available <= 0)
        {
            return;
        }

        // Never split a UTF-16 surrogate pair across two streamed JSON delta chunks.
        if (!isFinal && char.IsHighSurrogate(_stringBuffer[_stringBuffer.Length - 1]))
        {
            available--;
            if (available <= 0)
            {
                return;
            }
        }

        var slice = _stringBuffer.ToString(_htmlEmittedLength, available);
        if (!_htmlArrayEmitted)
        {
            _htmlArrayEmitted = true;
            EmitParamDelta(emitted, "html", new JsonArray());
        }

        EmitArrayItemDelta(emitted, "html", slice);
        _htmlEmittedLength += available;
    }

    private void EmitSnapshot(List<IntelligentUiDelta> emitted)
    {
        if (_snapshotEmitted)
        {
            return;
        }

        _snapshotEmitted = true;
        emitted.Add(new IntelligentUiDelta(
            ToolCallId,
            MessageId,
            IntelligentUiDeltaKind.Snapshot,
            InitialHeight: _initialHeight,
            Generating: true));
    }

    private void EmitParamDelta(List<IntelligentUiDelta> emitted, string key, JsonNode value)
    {
        EmitSnapshot(emitted);
        emitted.Add(new IntelligentUiDelta(
            ToolCallId,
            MessageId,
            IntelligentUiDeltaKind.AddProperty,
            PropertyName: key,
            Value: value));
    }

    private void EmitArrayItemDelta(List<IntelligentUiDelta> emitted, string arrayKey, string value)
    {
        EmitSnapshot(emitted);
        emitted.Add(new IntelligentUiDelta(
            ToolCallId,
            MessageId,
            IntelligentUiDeltaKind.AppendArrayItem,
            PropertyName: arrayKey,
            ArrayItem: value));
    }

    private static bool IsPrimitiveStart(char c) =>
        c is '-' or '+' or '.' or 't' or 'f' or 'n' or (>= '0' and <= '9');

    private static bool IsPrimitiveTerminator(char c) =>
        char.IsWhiteSpace(c) || c is ',' or '}' or ']';

    private static int HexValue(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        >= 'A' and <= 'F' => c - 'A' + 10,
        _ => -1,
    };
}
