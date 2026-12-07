using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 function call serializing to <c>{"@call": "...", "args": {...}}</c>.
/// </summary>
public class FunctionCall : BuilderBaseModel, IEquatable<FunctionCall>
{
    internal FunctionCall()
    {
        Call = string.Empty;
    }

    /// <summary>Initializes a new <see cref="FunctionCall"/>.</summary>
    /// <param name="call">Non-empty name of the function to invoke (serialized as <c>@call</c>).</param>
    /// <param name="args">Optional named arguments passed to the function.</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
    public FunctionCall(
        string call,
        IDictionary<string, DynamicValue>? args = null,
        string? catalogId = null)
    {
        if (string.IsNullOrWhiteSpace(call))
        {
            throw new A2uiValidationError("FunctionCall requires a non-empty '@call' name.");
        }

        Call = call;
        Args = args is not null ? new Dictionary<string, DynamicValue>(args, StringComparer.Ordinal) : null;
        CatalogId = catalogId;
    }

    /// <summary>Name of the function to invoke (serialized as <c>@call</c>).</summary>
    [BuilderProperty("@call", Required = true, Order = 0)]
    public string Call { get; set; }

    /// <summary>Optional named arguments for the function call.</summary>
    [BuilderProperty("args", Order = 1)]
    public Dictionary<string, DynamicValue>? Args { get; set; }

    /// <summary>Optional catalog ID overriding any surface-level default catalog.</summary>
    [BuilderProperty("catalogId", ValidationAliases = ["catalog_id"], Order = 2)]
    public string? CatalogId { get; set; }

    /// <summary>Deserializes and validates a <see cref="FunctionCall"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="FunctionCall"/> instance.</returns>
    public static FunctionCall FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<FunctionCall>(json, options);

    /// <inheritdoc />
    public bool Equals(FunctionCall? other) =>
        other is not null && JsonNode.DeepEquals(ToJsonObject(), other.ToJsonObject());

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is FunctionCall other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Call);
}
