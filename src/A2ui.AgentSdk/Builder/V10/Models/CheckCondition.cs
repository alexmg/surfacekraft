using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Condition expression for a v1.0 <see cref="CheckRule"/>: <see cref="DataBinding"/> or <see cref="FunctionCall"/>.</summary>
public sealed class CheckCondition : IBuilderValue
{
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public CheckCondition(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public CheckCondition(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator CheckCondition(DataBinding binding) => new(binding);
    public static implicit operator CheckCondition(FunctionCall call) => new(call);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context) =>
        Binding is not null ? Binding.SerializeToJson(context) : Call!.SerializeToJson(context);

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
    }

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
