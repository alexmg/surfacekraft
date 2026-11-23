using System.Text;
using A2UI.AgentSdk.Exceptions;

namespace A2UI.AgentSdk.Parser;

/// <summary>
/// Buffers plain conversational text and flushes non-empty runs as <see cref="TextPart"/>.
/// </summary>
public sealed class TextRun
{
    private readonly StringBuilder _buffer = new();
    private bool _started;
    private string _heldSpace = "";

    public void Emit(IList<StreamPart> parts, string text)
    {
        if (string.IsNullOrEmpty(text))
            return;

        var leftTrimmed = _started ? text : text.TrimStart();
        var body = leftTrimmed.TrimEnd();
        if (body.Length == 0)
        {
            if (_started)
                _heldSpace += text;
            return;
        }

        var start = _started ? 0 : text.IndexOf(body, StringComparison.Ordinal);
        parts.Add(new TextPart($"{_heldSpace}{body}"));
        _heldSpace = text[(start + body.Length)..];
        _started = true;
    }

    public void Reset()
    {
        _started = false;
        _heldSpace = "";
    }

    public void Add(string text)
    {
        if (!string.IsNullOrEmpty(text))
            _buffer.Append(text);
    }

    public void Flush(IList<StreamPart> parts, bool strip = false)
    {
        if (_buffer.Length == 0)
            return;
        var text = _buffer.ToString();
        _buffer.Clear();
        if (strip)
            text = text.Trim();
        if (text.Length > 0)
            parts.Add(new TextPart(text));
    }

    public void Flush(IList<ResponsePart> parts, bool strip = false)
    {
        if (_buffer.Length == 0)
            return;
        var text = _buffer.ToString();
        _buffer.Clear();
        if (strip)
            text = text.Trim();
        if (text.Length > 0)
            parts.Add(new TextPart(text));
    }
}

/// <summary>
/// Base lexer for a format that embeds A2UI blocks between open/close tags in a text stream.
/// </summary>
public abstract class BlockLexer
{
    private readonly string _openTag;
    private readonly string _closeTag;
    private readonly TextRun _textRun = new();
    private string _buffer = "";
    private bool _skipInvalidBlock;
    protected bool _inBlock;
    protected string _block = "";

    protected BlockLexer(string openTag, string closeTag)
    {
        _openTag = openTag;
        _closeTag = closeTag;
    }

    public IReadOnlyList<StreamPart> Append(string chunk)
    {
        var parts = new List<StreamPart>();
        _buffer += chunk;

        while (_buffer.Length > 0)
        {
            if (!_inBlock)
            {
                var idx = _buffer.IndexOf(_openTag, StringComparison.Ordinal);
                if (idx != -1)
                {
                    _textRun.Add(_buffer[..idx]);
                    _textRun.Flush(parts);
                    _buffer = _buffer[(idx + _openTag.Length)..];
                    _inBlock = true;
                    _skipInvalidBlock = false;
                    _block = "";
                    try
                    {
                        StartBlock();
                    }
                    catch (A2uiError err)
                    {
                        _skipInvalidBlock = true;
                        parts.Add(new ErrorPart(err));
                    }
                }
                else
                {
                    var partialLen = TrailingPrefixLen(_buffer, _openTag);
                    if (partialLen > 0)
                    {
                        _textRun.Add(_buffer[..^partialLen]);
                        _buffer = _buffer[^partialLen..];
                    }
                    else
                    {
                        _textRun.Add(_buffer);
                        _buffer = "";
                    }
                    break;
                }
            }
            else
            {
                var idx = _buffer.IndexOf(_closeTag, StringComparison.Ordinal);
                if (idx != -1)
                {
                    var beforeClose = _buffer[..idx];
                    _buffer = _buffer[(idx + _closeTag.Length)..];
                    if (!_skipInvalidBlock)
                    {
                        _block += beforeClose;
                        try
                        {
                            FinishBlock(parts, _block.Length);
                        }
                        catch (A2uiError err)
                        {
                            parts.Add(new ErrorPart(err));
                        }
                    }
                    _inBlock = false;
                    _skipInvalidBlock = false;
                    _block = "";
                }
                else
                {
                    if (_skipInvalidBlock)
                    {
                        var partialLen = TrailingPrefixLen(_buffer, _closeTag);
                        _buffer = partialLen > 0 ? _buffer[^partialLen..] : "";
                        break;
                    }
                    _block += _buffer;
                    _buffer = "";
                    var safeEnd = _block.Length - TrailingPrefixLen(_block, _closeTag);
                    try
                    {
                        StepBlock(parts, safeEnd);
                    }
                    catch (A2uiError err)
                    {
                        _skipInvalidBlock = true;
                        parts.Add(new ErrorPart(err));
                    }
                    break;
                }
            }
        }

        if (!_inBlock)
            _textRun.Flush(parts);

        return parts;
    }

    public IReadOnlyList<StreamPart> FinalizeStream()
    {
        var parts = new List<StreamPart>();
        if (!_inBlock)
        {
            if (_buffer.Length > 0)
            {
                _textRun.Add(_buffer);
                _buffer = "";
            }
            _textRun.Flush(parts);
            return parts;
        }

        if (_skipInvalidBlock)
        {
            _buffer = "";
            _block = "";
            _inBlock = false;
            _skipInvalidBlock = false;
            return parts;
        }

        _block += _buffer;
        _buffer = "";
        parts.Add(new ErrorPart(new A2uiCompilationParseError(
            $"Unclosed A2UI block: missing closing tag '{_closeTag}'.",
            rawContent: _block)));
        _block = "";
        _inBlock = false;
        return parts;
    }

    protected abstract void StartBlock();
    protected abstract void StepBlock(IList<StreamPart> parts, int safeEnd);
    protected abstract void FinishBlock(IList<StreamPart> parts, int end);

    private static int TrailingPrefixLen(string text, string tag)
    {
        var maxCheck = Math.Min(text.Length, tag.Length - 1);
        for (int length = maxCheck; length > 0; length--)
        {
            if (text.AsSpan(text.Length - length).SequenceEqual(tag.AsSpan(0, length)))
                return length;
        }
        return 0;
    }
}
