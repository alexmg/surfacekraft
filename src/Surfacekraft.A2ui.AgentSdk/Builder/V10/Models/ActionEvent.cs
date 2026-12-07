using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 agent-side event dispatched by an <see cref="A2uiAction"/>.</summary>
public sealed class ActionEvent : BuilderBaseModel
{
    internal ActionEvent()
    {
        Name = string.Empty;
    }

    /// <summary>Initializes a new <see cref="ActionEvent"/>.</summary>
    /// <param name="name">Non-empty name of the action to dispatch to the agent.</param>
    /// <param name="context">Optional key-value context pairs (literals, bindings, or function calls) resolved before dispatch.</param>
    /// <param name="userMessage">Optional human-readable message describing the user action, included in the outbound event.</param>
    public ActionEvent(
        string name,
        IDictionary<string, DynamicValue>? context = null,
        DynamicString? userMessage = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new A2uiValidationError("ActionEvent requires a non-empty 'name'.");
        }

        Name = name;
        UserMessage = userMessage;
        Context = context is not null
            ? new Dictionary<string, DynamicValue>(context, StringComparer.Ordinal)
            : null;
    }

    /// <summary>Name of the action dispatched to the agent.</summary>
    [BuilderProperty("name", Required = true, Order = 0)]
    public string Name { get; set; }

    /// <summary>Optional human-readable message describing the action performed by the user.</summary>
    [BuilderProperty("userMessage", ValidationAliases = ["user_message"], Order = 1)]
    public DynamicString? UserMessage { get; set; }

    /// <summary>Optional key-value action context payload resolved by the renderer.</summary>
    [BuilderProperty("context", Order = 2)]
    public Dictionary<string, DynamicValue>? Context { get; set; }

    /// <summary>Deserializes and validates an <see cref="ActionEvent"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="ActionEvent"/> instance.</returns>
    public static ActionEvent FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ActionEvent>(json, options);
}
