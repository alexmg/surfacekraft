using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 client-side validation rule applied to a checkable component.</summary>
public sealed class CheckRule : BuilderBaseModel
{
    internal CheckRule()
    {
        Condition = new DynamicBoolean(false);
        Message = string.Empty;
    }

    public CheckRule(DynamicBoolean condition, string message)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(message);
        Condition = condition;
        Message = message;
    }

    [BuilderProperty("condition", Required = true, Order = 0)]
    public DynamicBoolean Condition { get; set; }

    [BuilderProperty("message", Required = true, Order = 1)]
    public string Message { get; set; }

    public static CheckRule FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckRule>(json, options);
}
