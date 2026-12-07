using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 client-side validation rule applied to a checkable component.</summary>
public sealed class CheckRule : BuilderBaseModel
{
    internal CheckRule()
    {
        Condition = new DynamicBoolean(false);
        Message = string.Empty;
    }

    /// <summary>Initializes a new <see cref="CheckRule"/> instance.</summary>
    /// <param name="condition">The dynamic boolean expression indicating validity (<see langword="true"/> when valid).</param>
    /// <param name="message">The error message to display if the check fails.</param>
    public CheckRule(DynamicBoolean condition, string message)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(message);
        Condition = condition;
        Message = message;
    }

    /// <summary>The dynamic boolean expression evaluated to determine validity.</summary>
    [BuilderProperty("condition", Required = true, Order = 0)]
    public DynamicBoolean Condition { get; set; }

    /// <summary>The error message displayed if <see cref="Condition"/> evaluates to <see langword="false"/>.</summary>
    [BuilderProperty("message", Required = true, Order = 1)]
    public string Message { get; set; }

    /// <summary>Deserializes and validates a <see cref="CheckRule"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CheckRule"/> instance.</returns>
    public static CheckRule FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckRule>(json, options);
}
