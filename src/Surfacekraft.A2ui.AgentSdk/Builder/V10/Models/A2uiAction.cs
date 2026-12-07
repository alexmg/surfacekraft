using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 interaction handler dispatching either an agent <see cref="Event"/> or a
/// renderer/agent <see cref="FunctionCall"/> (mutually exclusive).
/// </summary>
public sealed class A2uiAction : BuilderBaseModel
{
    private A2uiAction()
    {
    }

    /// <summary>Initializes a new <see cref="A2uiAction"/> with either an agent <paramref name="event"/> or a <paramref name="functionCall"/>.</summary>
    /// <param name="event">The agent-side event to dispatch when triggered.</param>
    /// <param name="functionCall">The renderer-side or agent-side function call to execute when triggered.</param>
    public A2uiAction(ActionEvent? @event = null, FunctionCall? functionCall = null)
    {
        Event = @event;
        FunctionCall = functionCall;
        Validate();
    }

    /// <summary>Optional agent-side event to dispatch when triggered.</summary>
    [BuilderProperty("event", Order = 0)]
    public ActionEvent? Event { get; set; }

    /// <summary>Optional function call to execute when triggered.</summary>
    [BuilderProperty("functionCall", ValidationAliases = ["function_call"], Order = 1)]
    public FunctionCall? FunctionCall { get; set; }

    /// <summary>Creates an <see cref="A2uiAction"/> that dispatches an agent-side event.</summary>
    /// <param name="name">The event action name dispatched to the agent.</param>
    /// <param name="context">Optional key-value context payload resolved by the renderer.</param>
    /// <param name="userMessage">Optional human-readable message describing the user action.</param>
    /// <returns>A new <see cref="A2uiAction"/> configured with an <see cref="ActionEvent"/>.</returns>
    public static A2uiAction FromEvent(
        string name,
        IDictionary<string, DynamicValue>? context = null,
        DynamicString? userMessage = null) =>
        new(@event: new ActionEvent(name, context, userMessage));

    /// <summary>Creates an <see cref="A2uiAction"/> wrapping an existing <see cref="ActionEvent"/>.</summary>
    /// <param name="event">The event to wrap.</param>
    /// <returns>A new <see cref="A2uiAction"/> configured with <paramref name="event"/>.</returns>
    public static A2uiAction FromEvent(ActionEvent @event) => new(@event: @event);

    /// <summary>Creates an <see cref="A2uiAction"/> that invokes a <see cref="V10.FunctionCall"/>.</summary>
    /// <param name="functionCall">The function call to execute.</param>
    /// <returns>A new <see cref="A2uiAction"/> configured with <paramref name="functionCall"/>.</returns>
    public static A2uiAction FromFunctionCall(FunctionCall functionCall) => new(functionCall: functionCall);

    /// <summary>Implicitly converts an <see cref="ActionEvent"/> to an <see cref="A2uiAction"/>.</summary>
    /// <param name="event">The event to convert.</param>
    /// <returns>An <see cref="A2uiAction"/> dispatching <paramref name="event"/>.</returns>
    public static implicit operator A2uiAction(ActionEvent @event) => FromEvent(@event);

    /// <summary>Implicitly converts a <see cref="V10.FunctionCall"/> to an <see cref="A2uiAction"/>.</summary>
    /// <param name="functionCall">The function call to convert.</param>
    /// <returns>An <see cref="A2uiAction"/> executing <paramref name="functionCall"/>.</returns>
    public static implicit operator A2uiAction(FunctionCall functionCall) => FromFunctionCall(functionCall);

    /// <inheritdoc />
    public override void Validate()
    {
        if ((Event is null) == (FunctionCall is null))
        {
            throw new A2uiValidationError("Action requires exactly one of 'event' or 'functionCall'.");
        }
    }

    /// <summary>Deserializes and validates an <see cref="A2uiAction"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="A2uiAction"/> instance.</returns>
    public static A2uiAction FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<A2uiAction>(json, options);
}
