using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>Represents an A2UI action (either an <see cref="Event"/> or a <see cref="FunctionCall"/>).</summary>
/// <param name="Event">Client-to-server action event payload, when the action dispatches an event.</param>
/// <param name="FunctionCall">Client-side function call payload, when the action invokes a function.</param>
/// <param name="ProtocolFamily">Optional protocol family tag enforced during macro validation.</param>
public sealed record MacroAction(
    MacroActionEvent? Event = null,
    MacroFunctionCall? FunctionCall = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    /// <summary>Creates a <see cref="MacroAction"/> wrapping an event payload.</summary>
    public static MacroAction FromEvent(string name, JsonObject? context = null, string? userMessage = null, MacroVersionFamily? family = null) =>
        new(Event: new MacroActionEvent(name, context, userMessage, family), ProtocolFamily: family);

    /// <summary>Creates a <see cref="MacroAction"/> wrapping a client function call.</summary>
    public static MacroAction FromFunctionCall(MacroFunctionCall call, MacroVersionFamily? family = null) =>
        new(FunctionCall: call, ProtocolFamily: family ?? call.ProtocolFamily);

    /// <summary>Serializes this action into its wire-format JSON representation.</summary>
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
