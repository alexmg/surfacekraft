using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 validation check rule applied to a checkable component under <c>@checks</c>.</summary>
public sealed class CheckRule : BuilderBaseModel
{
    internal CheckRule()
    {
        Condition = null!;
    }

    public CheckRule(CheckCondition condition, string? message = null)
    {
        ArgumentNullException.ThrowIfNull(condition);
        Condition = condition;
        Message = message;
    }

    [BuilderProperty("condition", Required = true, Order = 0)]
    public CheckCondition Condition { get; set; }

    [BuilderProperty("message", Order = 1)]
    public string? Message { get; set; }

    public static CheckRule FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckRule>(json, options);
}
