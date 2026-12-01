using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Parser;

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
