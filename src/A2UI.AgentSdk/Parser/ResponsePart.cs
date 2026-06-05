using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Parser;

public sealed class ResponsePart
{
    private List<JsonObject>? _a2uiList;

    public string Text { get; }

    /// <summary>
    /// The A2UI JSON messages in this part, or <c>null</c> if this is a text-only part.
    /// </summary>
    public JsonArray? A2uiJson
    {
        get
        {
            if (_a2uiList is null) return null;
            var arr = new JsonArray();
            foreach (var item in _a2uiList)
                arr.Add((JsonNode)item.DeepClone());
            return arr;
        }
    }

    public ResponsePart(string text = "", JsonArray? a2uiJson = null)
    {
        Text = text;
        if (a2uiJson is not null)
        {
            _a2uiList = [];
            foreach (var item in a2uiJson.OfType<JsonObject>())
                _a2uiList.Add(item);
        }
    }

    /// <summary>Used by the streaming parser to create a part with a pre-built list.</summary>
    internal ResponsePart(string text, IReadOnlyList<JsonObject>? a2UiJson)
    {
        Text = text;
        _a2uiList = a2UiJson?.ToList();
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
