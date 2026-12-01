using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 dynamic value: literal primitive, array, literal object (without single-@ reserved keys),
/// <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.
/// </summary>
public sealed class DynamicValue : IBuilderValue
{
    private static readonly System.Text.RegularExpressions.Regex SingleAtKeyPattern =
        new("^@([^@]|$)", RegexOptions.Compiled);

    private readonly object _raw;

    private DynamicValue(object raw)
    {
        _raw = raw;
    }

    public object Value => _raw;

    public static DynamicValue FromString(string value) => new(value ?? throw new ArgumentNullException(nameof(value)));
    public static DynamicValue FromInt64(long value) => new(value);
    public static DynamicValue FromDouble(double value) => new(value);
    public static DynamicValue FromBoolean(bool value) => new(value);
    public static DynamicValue FromArray(IEnumerable<DynamicValue> items) => new(items.ToList());
    public static DynamicValue FromJsonArray(JsonArray array) => new((JsonArray)array.DeepClone());

    public static DynamicValue FromLiteralObject(JsonObject obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        foreach (var (key, _) in obj)
        {
            if (SingleAtKeyPattern.IsMatch(key))
            {
                throw new A2uiValidationError(
                    $"Literal object in v1.0 DynamicValue cannot contain reserved single-'@' property '{key}'.");
            }
        }

        return new((JsonObject)obj.DeepClone());
    }

    public static DynamicValue FromBinding(DataBinding binding) => new(binding ?? throw new ArgumentNullException(nameof(binding)));
    public static DynamicValue FromFunctionCall(FunctionCall call) => new(call ?? throw new ArgumentNullException(nameof(call)));
    public static DynamicValue FromBuilderValue(BuilderUnionValue value) => new(value ?? throw new ArgumentNullException(nameof(value)));
    public static DynamicValue FromModel(BuilderBaseModel model) => new(model ?? throw new ArgumentNullException(nameof(model)));

    public static implicit operator DynamicValue(string value) => FromString(value);
    public static implicit operator DynamicValue(int value) => FromInt64(value);
    public static implicit operator DynamicValue(long value) => FromInt64(value);
    public static implicit operator DynamicValue(double value) => FromDouble(value);
    public static implicit operator DynamicValue(float value) => FromDouble(value);
    public static implicit operator DynamicValue(decimal value) => FromDouble((double)value);
    public static implicit operator DynamicValue(bool value) => FromBoolean(value);
    public static implicit operator DynamicValue(DataBinding binding) => FromBinding(binding);
    public static implicit operator DynamicValue(FunctionCall call) => FromFunctionCall(call);
    public static implicit operator DynamicValue(DynamicString value) => new(value);
    public static implicit operator DynamicValue(DynamicNumber value) => new(value);
    public static implicit operator DynamicValue(DynamicBoolean value) => new(value);
    public static implicit operator DynamicValue(DynamicStringList value) => new(value);
    public static implicit operator DynamicValue(BuilderUnionValue value) => FromBuilderValue(value);
    public static implicit operator DynamicValue(JsonArray array) => FromJsonArray(array);
    public static implicit operator DynamicValue(JsonObject obj) => FromLiteralObject(obj);

    public JsonNode? ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context) =>
        ComponentTreeFlattener.SerializeValue(_raw, context);

    void IBuilderValue.ScanChildSlots(FlattenContext context) =>
        ComponentTreeFlattener.ScanValue(_raw, context);

    public static DynamicValue FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is null)
        {
            throw new A2uiValidationError("DynamicValue cannot be null.");
        }

        if (BuilderSerializer.TryGetStrictString(node, out var s)) return FromString(s);
        if (BuilderSerializer.TryGetStrictBool(node, out var b)) return FromBoolean(b);
        if (BuilderSerializer.TryGetStrictInt64(node, out var l)) return FromInt64(l);
        if (BuilderSerializer.TryGetStrictDouble(node, out var d)) return FromDouble(d);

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
            if (obj.ContainsKey("@path"))
            {
                return FromBinding(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return FromFunctionCall(FunctionCall.FromJson(obj, opts));
            }

            return FromLiteralObject(obj);
        }

        throw new A2uiValidationError("Unsupported JSON value for v1.0 DynamicValue.");
    }
}
