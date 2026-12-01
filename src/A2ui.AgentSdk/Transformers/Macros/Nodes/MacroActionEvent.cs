using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>Represents an A2UI action event (<c>name</c>, optional <c>userMessage</c>, optional <c>context</c>).</summary>
public sealed record MacroActionEvent(
    string Name,
    JsonObject? Context = null,
    string? UserMessage = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    public JsonObject ToJson()
    {
        var obj = new JsonObject
        {
            ["name"] = Name,
        };
        if (UserMessage is not null)
        {
            obj["userMessage"] = UserMessage;
        }
        if (Context is not null)
        {
            obj["context"] = Context.DeepClone();
        }
        return obj;
    }
}
