using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 interaction handler dispatching either an agent <see cref="Event"/> or a
/// renderer/agent <see cref="FunctionCall"/> (mutually exclusive).
/// </summary>
public sealed class A2uiAction : BuilderBaseModel
{
    private A2uiAction()
    {
    }

    public A2uiAction(ActionEvent? @event = null, FunctionCall? functionCall = null)
    {
        Event = @event;
        FunctionCall = functionCall;
        Validate();
    }

    [BuilderProperty("event", Order = 0)]
    public ActionEvent? Event { get; set; }

    [BuilderProperty("functionCall", ValidationAliases = ["function_call"], Order = 1)]
    public FunctionCall? FunctionCall { get; set; }

    public static A2uiAction FromEvent(
        string name,
        IDictionary<string, DynamicValue>? context = null,
        DynamicString? userMessage = null) =>
        new(@event: new ActionEvent(name, context, userMessage));

    public static A2uiAction FromEvent(ActionEvent @event) => new(@event: @event);

    public static A2uiAction FromFunctionCall(FunctionCall functionCall) => new(functionCall: functionCall);

    public static implicit operator A2uiAction(ActionEvent @event) => FromEvent(@event);
    public static implicit operator A2uiAction(FunctionCall functionCall) => FromFunctionCall(functionCall);

    public override void Validate()
    {
        if ((Event is null) == (FunctionCall is null))
        {
            throw new A2uiValidationError("Action requires exactly one of 'event' or 'functionCall'.");
        }
    }

    public static A2uiAction FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<A2uiAction>(json, options);
}
