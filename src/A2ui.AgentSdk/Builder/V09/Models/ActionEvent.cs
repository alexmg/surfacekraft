using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 server-side event dispatched by an <see cref="A2uiAction"/>.</summary>
public sealed class ActionEvent : BuilderBaseModel
{
    internal ActionEvent()
    {
        Name = string.Empty;
    }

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

    [BuilderProperty("name", Required = true, Order = 0)]
    public string Name { get; set; }

    [BuilderProperty("context", Order = 1)]
    public Dictionary<string, DynamicValue>? Context { get; set; }

    public static ActionEvent FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ActionEvent>(json, options);
}
