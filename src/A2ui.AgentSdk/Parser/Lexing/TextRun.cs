using System.Text;

namespace A2ui.AgentSdk.Parser;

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
