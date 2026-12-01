using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>Represents an A2UI action (either an <see cref="Event"/> or a <see cref="FunctionCall"/>).</summary>
public sealed record MacroAction(
    MacroActionEvent? Event = null,
    MacroFunctionCall? FunctionCall = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    public static MacroAction FromEvent(string name, JsonObject? context = null, string? userMessage = null, MacroVersionFamily? family = null) =>
        new(Event: new MacroActionEvent(name, context, userMessage, family), ProtocolFamily: family);

    public static MacroAction FromFunctionCall(MacroFunctionCall call, MacroVersionFamily? family = null) =>
        new(FunctionCall: call, ProtocolFamily: family ?? call.ProtocolFamily);

    public JsonObject ToJson(bool useV10)
    {
        if (Event is not null)
        {
            return new JsonObject { ["event"] = Event.ToJson() };
        }
        if (FunctionCall is not null)
        {
            return new JsonObject { ["functionCall"] = FunctionCall.ToJson(useV10) };
        }
        return new JsonObject();
    }
}
