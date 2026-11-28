using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Parser;

/// <summary>
/// A part yielded by a <see cref="ResponseStream"/>.
/// Either a <see cref="TextPart"/>, <see cref="A2uiPart"/>, or <see cref="ErrorPart"/>.
/// Also preserves backward-compatible properties (<see cref="ResponsePart.Text"/> and <see cref="ResponsePart.A2uiJson"/>)
/// on <see cref="ResponsePart"/>.
/// </summary>
public abstract class StreamPart
{
}

/// <summary>
/// Base class for a complete parsed part (<see cref="TextPart"/> or <see cref="A2uiPart"/>),
/// also supporting legacy <see cref="ResponsePart"/> usage with <c>Text</c> and <c>A2uiJson</c>.
/// </summary>
public class ResponsePart : StreamPart
{
    private List<JsonObject>? _a2uiList;

    /// <summary>
    /// Text content of this part (empty string if this is an A2UI-only part).
    /// </summary>
    public virtual string Text { get; }

    /// <summary>
    /// The A2UI JSON messages in this part as a <see cref="JsonArray"/>, or <c>null</c> if this is a text-only part.
    /// </summary>
    public virtual JsonArray? A2uiJson
    {
        get
        {
            if (_a2uiList is null) return null;
            var arr = new JsonArray();
            foreach (var item in _a2uiList)
                arr.Add(item.DeepClone());
            return arr;
        }
    }

    /// <summary>
    /// Read-only list of A2UI message objects in this part, or empty if text-only.
    /// </summary>
    public virtual IReadOnlyList<JsonObject> A2ui => _a2uiList ?? (IReadOnlyList<JsonObject>)[];

    public ResponsePart(string text = "", JsonArray? a2uiJson = null)
    {
        Text = text;
        if (a2uiJson is not null)
        {
            _a2uiList = [];
            foreach (var item in a2uiJson.OfType<JsonObject>())
                _a2uiList.Add((JsonObject)item.DeepClone());
        }
    }

    internal ResponsePart(string text, IReadOnlyList<JsonObject>? a2UiJson)
    {
        Text = text;
        _a2uiList = a2UiJson?.Select(m => (JsonObject)m.DeepClone()).ToList();
    }

    internal void AppendA2ui(JsonObject item)
    {
        _a2uiList ??= [];
        _a2uiList.Add(item);
    }

    internal void InitA2ui(JsonObject item)
    {
        _a2uiList = [item];
    }

    internal void ReplaceA2uiJson(List<JsonObject> items)
    {
        _a2uiList = items.Count > 0 ? items : null;
    }
}

/// <summary>
/// A slice of plain conversational text outside any A2UI block.
/// </summary>
public sealed class TextPart : ResponsePart
{
    public TextPart(string text)
        : base(text, (JsonArray?)null)
    {
    }
}

/// <summary>
/// A2UI messages compiled from one A2UI block (or progressive step).
/// </summary>
public sealed class A2uiPart : ResponsePart
{
    public override IReadOnlyList<JsonObject> A2ui { get; }

    public A2uiPart(IReadOnlyList<JsonObject> a2ui)
        : base("", a2ui)
    {
        A2ui = a2ui;
    }

    public A2uiPart(JsonArray a2uiJson)
        : base("", a2uiJson)
    {
        A2ui = a2uiJson.OfType<JsonObject>().Select(m => (JsonObject)m.DeepClone()).ToList();
    }
}

/// <summary>
/// A non-fatal A2UI error encountered while streaming an A2UI block.
/// </summary>
public sealed class ErrorPart : StreamPart
{
    public A2uiError Error { get; }

    public ErrorPart(A2uiError error)
    {
        Error = error;
    }
}

/// <summary>
/// An uncompiled A2UI string block extracted from an LLM response,
/// or extracted message dictionaries for backward compatibility.
/// </summary>
public sealed class RawA2uiPart : ResponsePart
{
    public override IReadOnlyList<JsonObject> A2ui { get; }

    /// <summary>
    /// Raw uncompiled payload text inside sentinel tags (or empty when constructed from parsed messages).
    /// </summary>
    public string A2uiRaw { get; }

    public RawA2uiPart(string a2uiRaw)
        : base("", (JsonArray?)null)
    {
        A2uiRaw = a2uiRaw;
        A2ui = [];
    }

    public RawA2uiPart(IReadOnlyList<JsonObject> a2ui)
        : base("", a2ui)
    {
        A2uiRaw = "";
        A2ui = a2ui;
    }
}

/// <summary>
/// A segment of an unwrapped LLM response containing text or raw A2UI.
/// </summary>
public sealed record RawResponsePart(ResponsePart Part, bool IsFinal = true);

