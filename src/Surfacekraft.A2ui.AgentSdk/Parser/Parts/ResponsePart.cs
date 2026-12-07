using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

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

    /// <summary>
    /// Initializes a new <see cref="ResponsePart"/> with optional text and A2UI JSON message array.
    /// </summary>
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
