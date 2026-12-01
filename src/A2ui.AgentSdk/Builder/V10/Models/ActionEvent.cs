using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 agent-side event dispatched by an <see cref="A2uiAction"/>.</summary>
public sealed class ActionEvent : BuilderBaseModel
{
    internal ActionEvent()
    {
        Name = string.Empty;
    }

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

    [BuilderProperty("name", Required = true, Order = 0)]
    public string Name { get; set; }

    [BuilderProperty("userMessage", ValidationAliases = ["user_message"], Order = 1)]
    public DynamicString? UserMessage { get; set; }

    [BuilderProperty("context", Order = 2)]
    public Dictionary<string, DynamicValue>? Context { get; set; }

    public static ActionEvent FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ActionEvent>(json, options);
}
