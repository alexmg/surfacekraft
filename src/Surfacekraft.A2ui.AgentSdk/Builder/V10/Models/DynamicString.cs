using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 dynamic string: literal <see cref="string"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicString : IBuilderValue, IEquatable<DynamicString>
{
    /// <summary>Literal string value, if constructed from a constant.</summary>
    public string? Literal { get; }

    /// <summary>Data model binding, if constructed from a <see cref="DataBinding"/>.</summary>
    public DataBinding? Binding { get; }

    /// <summary>Function call expression, if constructed from a <see cref="FunctionCall"/>.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a new <see cref="DynamicString"/> from a literal string.</summary>
    /// <param name="value">The literal string value.</param>
    public DynamicString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Literal = value;
    }

    /// <summary>Initializes a new <see cref="DynamicString"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data binding.</param>
    public DynamicString(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a new <see cref="DynamicString"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The function call.</param>
    public DynamicString(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Implicitly converts a <see cref="string"/> to a <see cref="DynamicString"/>.</summary>
    /// <param name="value">The literal string value.</param>
    /// <returns>A <see cref="DynamicString"/> wrapping <paramref name="value"/>.</returns>
    public static implicit operator DynamicString(string value) => new(value);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicString"/>.</summary>
    /// <param name="binding">The data binding.</param>
    /// <returns>A <see cref="DynamicString"/> wrapping <paramref name="binding"/>.</returns>
    public static implicit operator DynamicString(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicString"/>.</summary>
    /// <param name="call">The function call.</param>
    /// <returns>A <see cref="DynamicString"/> wrapping <paramref name="call"/>.</returns>
    public static implicit operator DynamicString(FunctionCall call) => new(call);

    /// <summary>Serializes this dynamic string to a <see cref="JsonNode"/>.</summary>
    /// <returns>The serialized JSON string, binding object, or function call object.</returns>
    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (Literal is not null) return JsonValue.Create(Literal);
        if (Binding is not null) return Binding.SerializeToJson(context);
        return Call!.SerializeToJson(context);
    }

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
    }

    /// <summary>Deserializes and validates a <see cref="DynamicString"/> from a JSON node.</summary>
    /// <param name="node">The wire-format JSON string, <c>@path</c> object, or <c>@call</c> object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicString"/> instance.</returns>
    public static DynamicString FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictString(node, out var s))
        {
            return new DynamicString(s);
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("@path"))
            {
                return new DynamicString(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new DynamicString(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected string, DataBinding (@path), or FunctionCall (@call) for DynamicString.");
    }

    /// <inheritdoc />
    public bool Equals(DynamicString? other) =>
        other is not null
        && string.Equals(Literal, other.Literal, StringComparison.Ordinal)
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj switch
    {
        DynamicString other => Equals(other),
        string s => Literal is not null && string.Equals(Literal, s, StringComparison.Ordinal),
        DataBinding b => Binding is not null && Binding.Equals(b),
        FunctionCall f => Call is not null && Call.Equals(f),
        _ => false,
    };

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}
