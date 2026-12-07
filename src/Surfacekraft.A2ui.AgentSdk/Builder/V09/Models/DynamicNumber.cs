using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 dynamic number: literal number, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicNumber : IBuilderValue, IEquatable<DynamicNumber>
{
    /// <summary>The literal 64-bit integer value, if this instance holds an integer literal.</summary>
    public long? IntLiteral { get; }

    /// <summary>The literal floating-point value, if this instance holds a floating-point literal.</summary>
    public double? FloatLiteral { get; }

    /// <summary>The data binding, if this instance is bound to the data model.</summary>
    public DataBinding? Binding { get; }

    /// <summary>The client-side function call, if this instance is computed dynamically.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a <see cref="DynamicNumber"/> from a 64-bit integer literal.</summary>
    /// <param name="value">The literal integer value.</param>
    public DynamicNumber(long value) => IntLiteral = value;

    /// <summary>Initializes a <see cref="DynamicNumber"/> from a 32-bit integer literal.</summary>
    /// <param name="value">The literal integer value.</param>
    public DynamicNumber(int value) => IntLiteral = value;

    /// <summary>Initializes a <see cref="DynamicNumber"/> from a double-precision floating-point literal.</summary>
    /// <param name="value">The literal floating-point value.</param>
    public DynamicNumber(double value) => FloatLiteral = value;

    /// <summary>Initializes a <see cref="DynamicNumber"/> from a single-precision floating-point literal.</summary>
    /// <param name="value">The literal floating-point value.</param>
    public DynamicNumber(float value) => FloatLiteral = value;

    /// <summary>Initializes a <see cref="DynamicNumber"/> from a decimal literal.</summary>
    /// <param name="value">The literal decimal value.</param>
    public DynamicNumber(decimal value) => FloatLiteral = (double)value;

    /// <summary>Initializes a <see cref="DynamicNumber"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public DynamicNumber(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a <see cref="DynamicNumber"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The client-side function call returning a number.</param>
    public DynamicNumber(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Gets the literal numeric value as a <see cref="double"/>, or <see langword="null"/> if not a literal.</summary>
    public double? NumericValue => IntLiteral.HasValue ? IntLiteral.Value : FloatLiteral;

    /// <summary>Implicitly converts an <see cref="int"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal integer value.</param>
    public static implicit operator DynamicNumber(int value) => new(value);

    /// <summary>Implicitly converts a <see cref="long"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal integer value.</param>
    public static implicit operator DynamicNumber(long value) => new(value);

    /// <summary>Implicitly converts a <see cref="double"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal floating-point value.</param>
    public static implicit operator DynamicNumber(double value) => new(value);

    /// <summary>Implicitly converts a <see cref="float"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal floating-point value.</param>
    public static implicit operator DynamicNumber(float value) => new(value);

    /// <summary>Implicitly converts a <see cref="decimal"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal decimal value.</param>
    public static implicit operator DynamicNumber(decimal value) => new(value);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public static implicit operator DynamicNumber(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="call">The client-side function call.</param>
    public static implicit operator DynamicNumber(FunctionCall call) => new(call);

    /// <summary>Serializes this dynamic number to a wire-format <see cref="JsonNode"/>.</summary>
    /// <returns>The serialized JSON representation.</returns>
    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (IntLiteral.HasValue)
        {
            return JsonValue.Create(IntLiteral.Value);
        }

        if (FloatLiteral.HasValue)
        {
            return JsonValue.Create(FloatLiteral.Value);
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

    /// <summary>Deserializes and validates a <see cref="DynamicNumber"/> from a wire <see cref="JsonNode"/>.</summary>
    /// <param name="node">The wire-format JSON node.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicNumber"/> instance.</returns>
    public static DynamicNumber FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictInt64(node, out var lv))
        {
            return new DynamicNumber(lv);
        }

        if (BuilderSerializer.TryGetStrictDouble(node, out var dv))
        {
            return new DynamicNumber(dv);
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("path"))
            {
                return new DynamicNumber(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new DynamicNumber(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected number, DataBinding, or FunctionCall for DynamicNumber.");
    }

    /// <inheritdoc />
    public bool Equals(DynamicNumber? other)
    {
        if (other is null)
        {
            return false;
        }

        return IntLiteral == other.IntLiteral
               && Nullable.Equals(FloatLiteral, other.FloatLiteral)
               && Equals(Binding, other.Binding)
               && Equals(Call, other.Call);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is DynamicNumber other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(IntLiteral, FloatLiteral, Binding, Call);
}
