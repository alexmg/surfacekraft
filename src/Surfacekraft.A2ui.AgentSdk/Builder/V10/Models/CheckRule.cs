using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 validation check rule applied to a checkable component under <c>@checks</c>.</summary>
public sealed class CheckRule : BuilderBaseModel
{
    internal CheckRule()
    {
        Condition = null!;
    }

    /// <summary>Initializes a new <see cref="CheckRule"/>.</summary>
    /// <param name="condition">The validation condition (data binding or function call).</param>
    /// <param name="message">Optional fallback error message displayed when the check fails.</param>
    public CheckRule(CheckCondition condition, string? message = null)
    {
        ArgumentNullException.ThrowIfNull(condition);
        Condition = condition;
        Message = message;
    }

    /// <summary>Path or function call evaluating to a validation result or boolean.</summary>
    [BuilderProperty("condition", Required = true, Order = 0)]
    public CheckCondition Condition { get; set; }

    /// <summary>Optional fallback error message displayed when the condition fails.</summary>
    [BuilderProperty("message", Order = 1)]
    public string? Message { get; set; }

    /// <summary>Deserializes and validates a <see cref="CheckRule"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CheckRule"/> instance.</returns>
    public static CheckRule FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckRule>(json, options);
}
