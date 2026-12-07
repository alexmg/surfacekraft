using System.Text;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Buffers plain conversational text and flushes non-empty runs as <see cref="TextPart"/>.
/// </summary>
public sealed class TextRun
{
    private readonly StringBuilder _buffer = new();
    private bool _started;
    private string _heldSpace = "";

    /// <summary>
    /// Emits trimmed incremental text chunks while preserving interstitial whitespace across emissions.
    /// </summary>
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

    /// <summary>
    /// Resets incremental emission state and clears held interstitial whitespace.
    /// </summary>
    public void Reset()
    {
        _started = false;
        _heldSpace = "";
    }

    /// <summary>
    /// Appends <paramref name="text"/> to the internal buffer.
    /// </summary>
    public void Add(string text)
    {
        if (!string.IsNullOrEmpty(text))
            _buffer.Append(text);
    }

    /// <summary>
    /// Flushes the buffered text as a <see cref="TextPart"/> into <paramref name="parts"/>.
    /// </summary>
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

    /// <summary>
    /// Flushes the buffered text as a <see cref="TextPart"/> into <paramref name="parts"/>.
    /// </summary>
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
