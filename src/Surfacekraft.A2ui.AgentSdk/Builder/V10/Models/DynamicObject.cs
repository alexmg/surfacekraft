using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 dynamic structured object: strongly-typed <typeparamref name="TModel"/>,
/// <see cref="DataBinding"/> (<c>{"@path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"@call": "..."}</c>).
/// </summary>
/// <typeparam name="TModel">The strongly-typed <see cref="BuilderBaseModel"/> type.</typeparam>
public sealed class DynamicObject<TModel> : BuilderUnionValue
    where TModel : BuilderBaseModel
{
    /// <summary>Literal structured model value, if constructed from a constant object.</summary>
    public TModel? Literal { get; }

    /// <summary>Data model binding, if constructed from a <see cref="DataBinding"/>.</summary>
    public DataBinding? Binding { get; }

    /// <summary>Function call expression, if constructed from a <see cref="FunctionCall"/>.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a new <see cref="DynamicObject{TModel}"/> from a literal model instance.</summary>
    /// <param name="value">The literal model value.</param>
    public DynamicObject(TModel value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Literal = value;
    }

    /// <summary>Initializes a new <see cref="DynamicObject{TModel}"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data binding.</param>
    public DynamicObject(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a new <see cref="DynamicObject{TModel}"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The function call.</param>
    public DynamicObject(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Implicitly converts a <typeparamref name="TModel"/> instance to a <see cref="DynamicObject{TModel}"/>.</summary>
    /// <param name="value">The literal model value.</param>
    /// <returns>A <see cref="DynamicObject{TModel}"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicObject<TModel>(TModel value) => new(value);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicObject{TModel}"/>.</summary>
    /// <param name="binding">The data binding.</param>
    /// <returns>A <see cref="DynamicObject{TModel}"/> wrapping <paramref name="binding"/>.</returns>
    public static implicit operator DynamicObject<TModel>(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicObject{TModel}"/>.</summary>
    /// <param name="call">The function call.</param>
    /// <returns>A <see cref="DynamicObject{TModel}"/> wrapping <paramref name="call"/>.</returns>
    public static implicit operator DynamicObject<TModel>(FunctionCall call) => new(call);

    /// <inheritdoc />
    protected override object? GetInnerValue() =>
        Literal is not null ? Literal : Binding is not null ? Binding : Call;

    /// <summary>Deserializes and validates a <see cref="DynamicObject{TModel}"/> from a JSON node.</summary>
    /// <param name="node">The wire-format JSON object, <c>@path</c> binding, or <c>@call</c> invocation.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicObject{TModel}"/> instance.</returns>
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
