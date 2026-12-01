using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 dynamic structured object: strongly-typed <typeparamref name="TModel"/>,
/// <see cref="DataBinding"/> (<c>{"@path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"@call": "..."}</c>).
/// </summary>
public sealed class DynamicObject<TModel> : BuilderUnionValue
    where TModel : BuilderBaseModel
{
    public TModel? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicObject(TModel value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Literal = value;
    }

    public DynamicObject(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicObject(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator DynamicObject<TModel>(TModel value) => new(value);
    public static implicit operator DynamicObject<TModel>(DataBinding binding) => new(binding);
    public static implicit operator DynamicObject<TModel>(FunctionCall call) => new(call);

    protected override object? GetInnerValue() =>
        Literal is not null ? Literal : Binding is not null ? Binding : Call;

    public static DynamicObject<TModel> FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("@path") && obj.Count == 1)
            {
                return new DynamicObject<TModel>(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new DynamicObject<TModel>(FunctionCall.FromJson(obj, opts));
            }

            return new DynamicObject<TModel>(BuilderBaseModel.FromJson<TModel>(obj, opts));
        }

        throw new A2uiValidationError(
            $"Expected {typeof(TModel).Name} object, DataBinding (@path), or FunctionCall (@call) for DynamicObject<{typeof(TModel).Name}>.");
    }
}
