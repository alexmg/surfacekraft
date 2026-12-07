using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>
/// A2UI v0.9 dynamic value: literal primitive, array, configuration object,
/// <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.
/// </summary>
public sealed class DynamicValue : IBuilderValue
{
    private readonly object _raw;

    private DynamicValue(object raw)
    {
        _raw = raw;
    }

    /// <summary>Gets the underlying wrapped literal, binding, function call, or model object.</summary>
    public object Value => _raw;

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a literal string.</summary>
    /// <param name="value">The literal string value.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromString(string value) => new(value ?? throw new ArgumentNullException(nameof(value)));

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a 64-bit integer.</summary>
    /// <param name="value">The literal integer value.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromInt64(long value) => new(value);

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a double-precision floating-point number.</summary>
    /// <param name="value">The literal floating-point value.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromDouble(double value) => new(value);

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a literal boolean.</summary>
    /// <param name="value">The literal boolean value.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromBoolean(bool value) => new(value);

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a sequence of <see cref="DynamicValue"/> items.</summary>
    /// <param name="items">The array elements.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromArray(IEnumerable<DynamicValue> items) => new(items.ToList());

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a cloned <see cref="JsonArray"/>.</summary>
    /// <param name="array">The JSON array.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromJsonArray(JsonArray array) => new((JsonArray)array.DeepClone());

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a cloned <see cref="JsonObject"/>.</summary>
    /// <param name="obj">The JSON object.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromJsonObject(JsonObject obj) => new((JsonObject)obj.DeepClone());

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromBinding(DataBinding binding) => new(binding ?? throw new ArgumentNullException(nameof(binding)));

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The client-side function call.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromFunctionCall(FunctionCall call) => new(call ?? throw new ArgumentNullException(nameof(call)));

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a <see cref="BuilderUnionValue"/>.</summary>
    /// <param name="value">The union value.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromBuilderValue(BuilderUnionValue value) => new(value ?? throw new ArgumentNullException(nameof(value)));

    /// <summary>Creates a <see cref="DynamicValue"/> wrapping a <see cref="BuilderBaseModel"/>.</summary>
    /// <param name="model">The builder model.</param>
    /// <returns>A new <see cref="DynamicValue"/>.</returns>
    public static DynamicValue FromModel(BuilderBaseModel model) => new(model ?? throw new ArgumentNullException(nameof(model)));

    /// <summary>Implicitly converts a <see cref="string"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The literal string value.</param>
    public static implicit operator DynamicValue(string value) => FromString(value);

    /// <summary>Implicitly converts an <see cref="int"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The literal integer value.</param>
    public static implicit operator DynamicValue(int value) => FromInt64(value);

    /// <summary>Implicitly converts a <see cref="long"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The literal integer value.</param>
    public static implicit operator DynamicValue(long value) => FromInt64(value);

    /// <summary>Implicitly converts a <see cref="double"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The literal floating-point value.</param>
    public static implicit operator DynamicValue(double value) => FromDouble(value);

    /// <summary>Implicitly converts a <see cref="float"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The literal floating-point value.</param>
    public static implicit operator DynamicValue(float value) => FromDouble(value);

    /// <summary>Implicitly converts a <see cref="decimal"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The literal decimal value.</param>
    public static implicit operator DynamicValue(decimal value) => FromDouble((double)value);

    /// <summary>Implicitly converts a <see cref="bool"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The literal boolean value.</param>
    public static implicit operator DynamicValue(bool value) => FromBoolean(value);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public static implicit operator DynamicValue(DataBinding binding) => FromBinding(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="call">The client-side function call.</param>
    public static implicit operator DynamicValue(FunctionCall call) => FromFunctionCall(call);

    /// <summary>Implicitly converts a <see cref="DynamicString"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The dynamic string.</param>
    public static implicit operator DynamicValue(DynamicString value) => new(value);

    /// <summary>Implicitly converts a <see cref="DynamicNumber"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The dynamic number.</param>
    public static implicit operator DynamicValue(DynamicNumber value) => new(value);

    /// <summary>Implicitly converts a <see cref="DynamicBoolean"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The dynamic boolean.</param>
    public static implicit operator DynamicValue(DynamicBoolean value) => new(value);

    /// <summary>Implicitly converts a <see cref="DynamicStringList"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The dynamic string list.</param>
    public static implicit operator DynamicValue(DynamicStringList value) => new(value);

    /// <summary>Implicitly converts a <see cref="BuilderUnionValue"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="value">The union value.</param>
    public static implicit operator DynamicValue(BuilderUnionValue value) => FromBuilderValue(value);

    /// <summary>Implicitly converts a <see cref="JsonArray"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="array">The JSON array.</param>
    public static implicit operator DynamicValue(JsonArray array) => FromJsonArray(array);

    /// <summary>Implicitly converts a <see cref="JsonObject"/> to a <see cref="DynamicValue"/>.</summary>
    /// <param name="obj">The JSON object.</param>
    public static implicit operator DynamicValue(JsonObject obj) => FromJsonObject(obj);

    /// <summary>Serializes this dynamic value to a wire-format <see cref="JsonNode"/>.</summary>
    /// <returns>The serialized JSON representation.</returns>
    public JsonNode? ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context) =>
        ComponentTreeFlattener.SerializeValue(_raw, context);

    void IBuilderValue.ScanChildSlots(FlattenContext context) =>
        ComponentTreeFlattener.ScanValue(_raw, context);

    /// <summary>Deserializes and validates a <see cref="DynamicValue"/> from a wire <see cref="JsonNode"/>.</summary>
    /// <param name="node">The wire-format JSON node.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicValue"/> instance.</returns>
    public static DynamicValue FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is null)
        {
            throw new A2uiValidationError("DynamicValue cannot be null.");
        }

        if (BuilderSerializer.TryGetStrictString(node, out var s))
        {
            return FromString(s);
        }

        if (BuilderSerializer.TryGetStrictBool(node, out var b))
        {
            return FromBoolean(b);
        }

        if (BuilderSerializer.TryGetStrictInt64(node, out var l))
        {
            return FromInt64(l);
        }

        if (BuilderSerializer.TryGetStrictDouble(node, out var d))
        {
            return FromDouble(d);
        }

        if (node is JsonArray arr)
        {
            var items = new List<DynamicValue>(arr.Count);
            foreach (var item in arr)
            {
                items.Add(FromJson(item, opts));
            }
            return FromArray(items);
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("path") && obj.Count == 1)
            {
                return FromBinding(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return FromFunctionCall(FunctionCall.FromJson(obj, opts));
            }

            return FromJsonObject(obj);
        }

        throw new A2uiValidationError("Unsupported JSON value for DynamicValue.");
    }
}
