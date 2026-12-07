using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 dynamic string: literal <see cref="string"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicString : IBuilderValue, IEquatable<DynamicString>
{
    /// <summary>The literal string value, if this instance holds a literal.</summary>
    public string? Literal { get; }

    /// <summary>The data binding, if this instance is bound to the data model.</summary>
    public DataBinding? Binding { get; }

    /// <summary>The client-side function call, if this instance is computed dynamically.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a <see cref="DynamicString"/> from a literal string.</summary>
    /// <param name="value">The literal string value.</param>
    public DynamicString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Literal = value;
    }

    /// <summary>Initializes a <see cref="DynamicString"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public DynamicString(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a <see cref="DynamicString"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The client-side function call returning a string.</param>
    public DynamicString(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Implicitly converts a <see cref="string"/> to a <see cref="DynamicString"/>.</summary>
    /// <param name="value">The literal string value.</param>
    public static implicit operator DynamicString(string value) => new(value);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicString"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public static implicit operator DynamicString(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicString"/>.</summary>
    /// <param name="call">The client-side function call.</param>
    public static implicit operator DynamicString(FunctionCall call) => new(call);

    /// <summary>Serializes this dynamic string to a wire-format <see cref="JsonNode"/>.</summary>
    /// <returns>The serialized JSON representation.</returns>
    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (Literal is not null)
        {
            return JsonValue.Create(Literal);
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

    /// <summary>Deserializes and validates a <see cref="DynamicString"/> from a wire <see cref="JsonNode"/>.</summary>
    /// <param name="node">The wire-format JSON node.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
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
            if (obj.ContainsKey("path"))
            {
                return new DynamicString(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new DynamicString(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected string, DataBinding, or FunctionCall for DynamicString.");
    }

    /// <inheritdoc />
    public bool Equals(DynamicString? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(Literal, other.Literal, StringComparison.Ordinal)
               && Equals(Binding, other.Binding)
               && Equals(Call, other.Call);
    }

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
