using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 dynamic boolean: literal <see cref="bool"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicBoolean : IBuilderValue, IEquatable<DynamicBoolean>
{
    /// <summary>The literal boolean value, if this instance holds a literal.</summary>
    public bool? Literal { get; }

    /// <summary>The data binding, if this instance is bound to the data model.</summary>
    public DataBinding? Binding { get; }

    /// <summary>The client-side function call, if this instance is computed dynamically.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a <see cref="DynamicBoolean"/> from a literal boolean value.</summary>
    /// <param name="value">The literal boolean value.</param>
    public DynamicBoolean(bool value) => Literal = value;

    /// <summary>Initializes a <see cref="DynamicBoolean"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public DynamicBoolean(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a <see cref="DynamicBoolean"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The client-side function call returning a boolean.</param>
    public DynamicBoolean(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Implicitly converts a <see cref="bool"/> to a <see cref="DynamicBoolean"/>.</summary>
    /// <param name="value">The literal boolean value.</param>
    public static implicit operator DynamicBoolean(bool value) => new(value);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicBoolean"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public static implicit operator DynamicBoolean(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicBoolean"/>.</summary>
    /// <param name="call">The client-side function call.</param>
    public static implicit operator DynamicBoolean(FunctionCall call) => new(call);

    /// <summary>Serializes this dynamic boolean to a wire-format <see cref="JsonNode"/>.</summary>
    /// <returns>The serialized JSON representation.</returns>
    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (Literal.HasValue)
        {
            return JsonValue.Create(Literal.Value);
        }

        if (Binding is not null)
        {
            return Binding.SerializeToJson(context);
        }

        return Call!.SerializeToJson(context);
    }

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
    }

    /// <summary>Deserializes and validates a <see cref="DynamicBoolean"/> from a wire <see cref="JsonNode"/>.</summary>
    /// <param name="node">The wire-format JSON node.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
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
            if (obj.ContainsKey("path"))
            {
                return new DynamicBoolean(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new DynamicBoolean(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected boolean, DataBinding, or FunctionCall for DynamicBoolean.");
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
