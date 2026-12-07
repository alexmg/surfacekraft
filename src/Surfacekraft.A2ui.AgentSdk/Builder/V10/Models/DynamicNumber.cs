using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 dynamic number: literal number, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicNumber : IBuilderValue, IEquatable<DynamicNumber>
{
    /// <summary>Literal 64-bit integer value, if constructed from an integer literal.</summary>
    public long? IntLiteral { get; }

    /// <summary>Literal floating-point value, if constructed from a floating-point or decimal literal.</summary>
    public double? FloatLiteral { get; }

    /// <summary>Data model binding, if constructed from a <see cref="DataBinding"/>.</summary>
    public DataBinding? Binding { get; }

    /// <summary>Function call expression, if constructed from a <see cref="FunctionCall"/>.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a new <see cref="DynamicNumber"/> from a <see cref="long"/> literal.</summary>
    /// <param name="value">The literal 64-bit integer value.</param>
    public DynamicNumber(long value) => IntLiteral = value;

    /// <summary>Initializes a new <see cref="DynamicNumber"/> from an <see cref="int"/> literal.</summary>
    /// <param name="value">The literal 32-bit integer value.</param>
    public DynamicNumber(int value) => IntLiteral = value;

    /// <summary>Initializes a new <see cref="DynamicNumber"/> from a <see cref="double"/> literal.</summary>
    /// <param name="value">The literal double-precision floating-point value.</param>
    public DynamicNumber(double value) => FloatLiteral = value;

    /// <summary>Initializes a new <see cref="DynamicNumber"/> from a <see cref="float"/> literal.</summary>
    /// <param name="value">The literal single-precision floating-point value.</param>
    public DynamicNumber(float value) => FloatLiteral = value;

    /// <summary>Initializes a new <see cref="DynamicNumber"/> from a <see cref="decimal"/> literal.</summary>
    /// <param name="value">The literal decimal value (converted to <see cref="double"/>).</param>
    public DynamicNumber(decimal value) => FloatLiteral = (double)value;

    /// <summary>Initializes a new <see cref="DynamicNumber"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data binding.</param>
    public DynamicNumber(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a new <see cref="DynamicNumber"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The function call.</param>
    public DynamicNumber(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Unified numeric literal value as a <see cref="double"/>, or <see langword="null"/> when backed by a binding or function call.</summary>
    public double? NumericValue => IntLiteral.HasValue ? IntLiteral.Value : FloatLiteral;

    /// <summary>Implicitly converts an <see cref="int"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal integer value.</param>
    /// <returns>A <see cref="DynamicNumber"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicNumber(int value) => new(value);

    /// <summary>Implicitly converts a <see cref="long"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal 64-bit integer value.</param>
    /// <returns>A <see cref="DynamicNumber"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicNumber(long value) => new(value);

    /// <summary>Implicitly converts a <see cref="double"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal floating-point value.</param>
    /// <returns>A <see cref="DynamicNumber"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicNumber(double value) => new(value);

    /// <summary>Implicitly converts a <see cref="float"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal floating-point value.</param>
    /// <returns>A <see cref="DynamicNumber"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicNumber(float value) => new(value);

    /// <summary>Implicitly converts a <see cref="decimal"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="value">The literal decimal value.</param>
    /// <returns>A <see cref="DynamicNumber"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicNumber(decimal value) => new(value);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="binding">The data binding.</param>
    /// <returns>A <see cref="DynamicNumber"/> wrapping <paramref name="binding"/>.</returns>
    public static implicit operator DynamicNumber(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicNumber"/>.</summary>
    /// <param name="call">The function call.</param>
    /// <returns>A <see cref="DynamicNumber"/> wrapping <paramref name="call"/>.</returns>
    public static implicit operator DynamicNumber(FunctionCall call) => new(call);

    /// <summary>Serializes this dynamic number to a <see cref="JsonNode"/>.</summary>
    /// <returns>The serialized JSON number, binding object, or function call object.</returns>
    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (IntLiteral.HasValue) return JsonValue.Create(IntLiteral.Value);
        if (FloatLiteral.HasValue) return JsonValue.Create(FloatLiteral.Value);
        if (Binding is not null) return Binding.SerializeToJson(context);
        return Call!.SerializeToJson(context);
    }

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
    }

    /// <summary>Deserializes and validates a <see cref="DynamicNumber"/> from a JSON node.</summary>
    /// <param name="node">The wire-format JSON number, <c>@path</c> object, or <c>@call</c> object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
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
            if (obj.ContainsKey("@path"))
            {
                return new DynamicNumber(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new DynamicNumber(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected number, DataBinding (@path), or FunctionCall (@call) for DynamicNumber.");
    }

    /// <inheritdoc />
    public bool Equals(DynamicNumber? other) =>
        other is not null
        && IntLiteral == other.IntLiteral
        && Nullable.Equals(FloatLiteral, other.FloatLiteral)
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is DynamicNumber other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(IntLiteral, FloatLiteral, Binding, Call);
}
