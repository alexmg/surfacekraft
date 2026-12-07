using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 server-side event dispatched by an <see cref="A2uiAction"/>.</summary>
public sealed class ActionEvent : BuilderBaseModel
{
    internal ActionEvent()
    {
        Name = string.Empty;
    }

    /// <summary>Initializes a new <see cref="ActionEvent"/> instance.</summary>
    /// <param name="name">The non-empty name of the action dispatched to the server.</param>
    /// <param name="context">Optional key-value context entries sent with the action.</param>
    public ActionEvent(string name, IDictionary<string, DynamicValue>? context = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new A2uiValidationError("ActionEvent requires a non-empty 'name'.");
        }

        Name = name;
        Context = context is not null
            ? new Dictionary<string, DynamicValue>(context, StringComparer.Ordinal)
            : null;
    }

    /// <summary>The name of the action dispatched to the server.</summary>
    [BuilderProperty("name", Required = true, Order = 0)]
    public string Name { get; set; }

    /// <summary>Optional key-value context entries evaluated when the event is dispatched.</summary>
    [BuilderProperty("context", Order = 1)]
    public Dictionary<string, DynamicValue>? Context { get; set; }

    /// <summary>Deserializes and validates an <see cref="ActionEvent"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="ActionEvent"/> instance.</returns>
    public static ActionEvent FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ActionEvent>(json, options);
}
