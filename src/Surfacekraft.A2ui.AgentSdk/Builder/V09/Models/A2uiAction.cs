using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>
/// A2UI v0.9 interaction handler dispatching either a server <see cref="Event"/> or a client
/// <see cref="FunctionCall"/> (mutually exclusive).
/// </summary>
public sealed class A2uiAction : BuilderBaseModel
{
    private A2uiAction()
    {
    }

    /// <summary>Initializes a new <see cref="A2uiAction"/> with either an <paramref name="event"/> or a <paramref name="functionCall"/>.</summary>
    /// <param name="event">The server-side event to dispatch.</param>
    /// <param name="functionCall">The client-side function call to execute.</param>
    public A2uiAction(ActionEvent? @event = null, FunctionCall? functionCall = null)
    {
        Event = @event;
        FunctionCall = functionCall;
        Validate();
    }

    /// <summary>The server-side event to dispatch when triggered.</summary>
    [BuilderProperty("event", Order = 0)]
    public ActionEvent? Event { get; set; }

    /// <summary>The client-side function call to execute when triggered.</summary>
    [BuilderProperty("functionCall", ValidationAliases = ["function_call"], Order = 1)]
    public FunctionCall? FunctionCall { get; set; }

    /// <summary>Creates an <see cref="A2uiAction"/> that dispatches a named server event.</summary>
    /// <param name="name">The action name dispatched to the server.</param>
    /// <param name="context">Optional key-value context entries evaluated and included with the event.</param>
    /// <returns>A new <see cref="A2uiAction"/> configured with an <see cref="ActionEvent"/>.</returns>
    public static A2uiAction FromEvent(string name, IDictionary<string, DynamicValue>? context = null) =>
        new(@event: new ActionEvent(name, context));

    /// <summary>Creates an <see cref="A2uiAction"/> from an <see cref="ActionEvent"/>.</summary>
    /// <param name="event">The server-side event.</param>
    /// <returns>A new <see cref="A2uiAction"/> wrapping <paramref name="event"/>.</returns>
    public static A2uiAction FromEvent(ActionEvent @event) => new(@event: @event);

    /// <summary>Creates an <see cref="A2uiAction"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="functionCall">The client-side function call.</param>
    /// <returns>A new <see cref="A2uiAction"/> wrapping <paramref name="functionCall"/>.</returns>
    public static A2uiAction FromFunctionCall(FunctionCall functionCall) => new(functionCall: functionCall);

    /// <summary>Implicitly converts an <see cref="ActionEvent"/> to an <see cref="A2uiAction"/>.</summary>
    /// <param name="event">The server-side event.</param>
    public static implicit operator A2uiAction(ActionEvent @event) => FromEvent(@event);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to an <see cref="A2uiAction"/>.</summary>
    /// <param name="functionCall">The client-side function call.</param>
    public static implicit operator A2uiAction(FunctionCall functionCall) => FromFunctionCall(functionCall);

    /// <inheritdoc />
    public override void Validate()
    {
        if ((Event is null) == (FunctionCall is null))
        {
            throw new A2uiValidationError("Action requires exactly one of 'event' or 'functionCall'.");
        }
    }

    /// <summary>Deserializes and validates an <see cref="A2uiAction"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="A2uiAction"/> instance.</returns>
    public static A2uiAction FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<A2uiAction>(json, options);
}
