using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 dynamic boolean: literal <see cref="bool"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicBoolean : IBuilderValue, IEquatable<DynamicBoolean>
{
    /// <summary>Literal boolean value, if constructed from a constant.</summary>
    public bool? Literal { get; }

    /// <summary>Data model binding, if constructed from a <see cref="DataBinding"/>.</summary>
    public DataBinding? Binding { get; }

    /// <summary>Function call expression, if constructed from a <see cref="FunctionCall"/>.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a new <see cref="DynamicBoolean"/> from a literal boolean.</summary>
    /// <param name="value">The literal boolean value.</param>
    public DynamicBoolean(bool value) => Literal = value;

    /// <summary>Initializes a new <see cref="DynamicBoolean"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data binding.</param>
    public DynamicBoolean(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a new <see cref="DynamicBoolean"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The function call.</param>
    public DynamicBoolean(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Implicitly converts a <see cref="bool"/> to a <see cref="DynamicBoolean"/>.</summary>
    /// <param name="value">The literal boolean value.</param>
    /// <returns>A <see cref="DynamicBoolean"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicBoolean(bool value) => new(value);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicBoolean"/>.</summary>
    /// <param name="binding">The data binding.</param>
    /// <returns>A <see cref="DynamicBoolean"/> wrapping <paramref name="binding"/>.</returns>
    public static implicit operator DynamicBoolean(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicBoolean"/>.</summary>
    /// <param name="call">The function call.</param>
    /// <returns>A <see cref="DynamicBoolean"/> wrapping <paramref name="call"/>.</returns>
    public static implicit operator DynamicBoolean(FunctionCall call) => new(call);

    /// <summary>Serializes this dynamic boolean to a <see cref="JsonNode"/>.</summary>
    /// <returns>The serialized JSON value, binding object, or function call object.</returns>
    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (Literal.HasValue) return JsonValue.Create(Literal.Value);
        if (Binding is not null) return Binding.SerializeToJson(context);
        return Call!.SerializeToJson(context);
    }

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
    }

    /// <summary>Deserializes and validates a <see cref="DynamicBoolean"/> from a JSON node.</summary>
    /// <param name="node">The wire-format JSON boolean, <c>@path</c> object, or <c>@call</c> object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicBoolean"/> instance.</returns>
    public static DynamicBoolean FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictBool(node, out var b))
        {
            return new DynamicBoolean(b);
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("@path"))
            {
                return new DynamicBoolean(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new DynamicBoolean(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected boolean, DataBinding (@path), or FunctionCall (@call) for DynamicBoolean.");
    }

    /// <inheritdoc />
    public bool Equals(DynamicBoolean? other) =>
        other is not null
        && Literal == other.Literal
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is DynamicBoolean other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}
