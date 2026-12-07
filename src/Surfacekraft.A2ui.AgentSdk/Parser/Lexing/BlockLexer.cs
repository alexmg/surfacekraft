using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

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
    /// <summary>
    /// Indicates whether the lexer is currently inside an open block.
    /// </summary>
    protected bool _inBlock;

    /// <summary>
    /// Buffers the raw text accumulated inside the active block.
    /// </summary>
    protected string _block = "";

    /// <summary>
    /// Initializes a new instance of the <see cref="BlockLexer"/> class with the specified block delimiters.
    /// </summary>
    protected BlockLexer(string openTag, string closeTag)
    {
        _openTag = openTag;
        _closeTag = closeTag;
    }

    /// <summary>
    /// Appends a streamed chunk of text and emits any completed text or block stream parts.
    /// </summary>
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

    /// <summary>
    /// Flushes any trailing buffered text and reports an error if a block was left unclosed at stream end.
    /// </summary>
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

    /// <summary>
    /// Called when an opening block delimiter is encountered to initialize per-block state.
    /// </summary>
    protected abstract void StartBlock();

    /// <summary>
    /// Called incrementally while inside a block as safe characters up to <paramref name="safeEnd"/> become available.
    /// </summary>
    protected abstract void StepBlock(IList<StreamPart> parts, int safeEnd);

    /// <summary>
    /// Called when the closing block delimiter is encountered with the final block length <paramref name="end"/>.
    /// </summary>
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
