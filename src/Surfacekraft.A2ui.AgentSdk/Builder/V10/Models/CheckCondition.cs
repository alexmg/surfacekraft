using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Condition expression for a v1.0 <see cref="CheckRule"/>: <see cref="DataBinding"/> or <see cref="FunctionCall"/>.</summary>
public sealed class CheckCondition : IBuilderValue
{
    /// <summary>Data model binding evaluating to a validation result or boolean, if constructed from a <see cref="DataBinding"/>.</summary>
    public DataBinding? Binding { get; }

    /// <summary>Function call evaluating to a validation result or boolean, if constructed from a <see cref="FunctionCall"/>.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a new <see cref="CheckCondition"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data binding condition expression.</param>
    public CheckCondition(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a new <see cref="CheckCondition"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The function call condition expression.</param>
    public CheckCondition(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="CheckCondition"/>.</summary>
    /// <param name="binding">The data binding to convert.</param>
    /// <returns>A <see cref="CheckCondition"/> wrapping <paramref name="binding"/>.</returns>
    public static implicit operator CheckCondition(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="CheckCondition"/>.</summary>
    /// <param name="call">The function call to convert.</param>
    /// <returns>A <see cref="CheckCondition"/> wrapping <paramref name="call"/>.</returns>
    public static implicit operator CheckCondition(FunctionCall call) => new(call);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context) =>
        Binding is not null ? Binding.SerializeToJson(context) : Call!.SerializeToJson(context);

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
    }

    /// <summary>Deserializes and validates a <see cref="CheckCondition"/> from a JSON node.</summary>
    /// <param name="node">The wire-format JSON node (<c>@path</c> or <c>@call</c> object).</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CheckCondition"/> instance.</returns>
    public static CheckCondition FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("@path"))
            {
                return new CheckCondition(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new CheckCondition(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected DataBinding (@path) or FunctionCall (@call) for v1.0 CheckRule.condition.");
    }
}
