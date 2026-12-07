using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>Represents an A2UI action event (<c>name</c>, optional <c>userMessage</c>, optional <c>context</c>).</summary>
/// <param name="Name">Action event identifier sent back to the agent.</param>
/// <param name="Context">Optional key-value context object serialized with the event.</param>
/// <param name="UserMessage">Optional conversational message emitted alongside the event.</param>
/// <param name="ProtocolFamily">Optional protocol family tag enforced during macro validation.</param>
public sealed record MacroActionEvent(
    string Name,
    JsonObject? Context = null,
    string? UserMessage = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    /// <summary>Serializes this action event to its JSON representation.</summary>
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
