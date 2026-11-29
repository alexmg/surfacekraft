using System.Text.Json;
using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>
/// A2UI v0.9 two-way data model binding serializing to <c>{"path": "..."}</c>.
/// Preserves both absolute (<c>/user/name</c>) and relative (<c>title</c>) paths verbatim.
/// </summary>
public sealed class DataBinding : BuilderBaseModel, IEquatable<DataBinding>
{
    internal DataBinding()
    {
        Path = string.Empty;
    }

    public DataBinding(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Path = path;
    }

    [BuilderProperty("path", Required = true)]
    public string Path { get; set; }

    public static DataBinding FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DataBinding>(json, options);

    public bool Equals(DataBinding? other) =>
        other is not null && string.Equals(Path, other.Path, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is DataBinding other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Path);

    public override string ToString() => $"DataBinding({Path})";
}

/// <summary>
/// A2UI v0.9 client-evaluated function call serializing to <c>{"call": "...", "args": {...}}</c>.
/// </summary>
public class FunctionCall : BuilderBaseModel, IEquatable<FunctionCall>
{
    internal FunctionCall()
    {
        Call = string.Empty;
    }

    public FunctionCall(
        string call,
        IDictionary<string, DynamicValue>? args = null,
        string? returnType = null)
    {
        if (string.IsNullOrWhiteSpace(call))
        {
            throw new A2uiValidationError("FunctionCall requires a non-empty 'call' name.");
        }

        Call = call;
        Args = args is not null ? new Dictionary<string, DynamicValue>(args, StringComparer.Ordinal) : null;
        ReturnType = returnType;
    }

    [BuilderProperty("call", Required = true, Order = 0)]
    public string Call { get; set; }

    [BuilderProperty("args", Order = 1)]
    public Dictionary<string, DynamicValue>? Args { get; set; }

    [BuilderProperty("returnType", ValidationAliases = ["return_type"], Order = 2)]
    public string? ReturnType { get; set; }

    public static FunctionCall FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<FunctionCall>(json, options);

    public bool Equals(FunctionCall? other)
    {
        if (other is null)
        {
            return false;
        }

        return JsonNode.DeepEquals(ToJsonObject(), other.ToJsonObject());
    }

    public override bool Equals(object? obj) => obj is FunctionCall other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Call);
}

/// <summary>A2UI v0.9 dynamic string: literal <see cref="string"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicString : IBuilderValue, IEquatable<DynamicString>
{
    public string? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Literal = value;
    }

    public DynamicString(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicString(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator DynamicString(string value) => new(value);
    public static implicit operator DynamicString(DataBinding binding) => new(binding);
    public static implicit operator DynamicString(FunctionCall call) => new(call);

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

    public override bool Equals(object? obj) => obj switch
    {
        DynamicString other => Equals(other),
        string s => Literal is not null && string.Equals(Literal, s, StringComparison.Ordinal),
        DataBinding b => Binding is not null && Binding.Equals(b),
        FunctionCall f => Call is not null && Call.Equals(f),
        _ => false,
    };

    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}

/// <summary>A2UI v0.9 dynamic number: literal number, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicNumber : IBuilderValue, IEquatable<DynamicNumber>
{
    public long? IntLiteral { get; }
    public double? FloatLiteral { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicNumber(long value) => IntLiteral = value;
    public DynamicNumber(int value) => IntLiteral = value;
    public DynamicNumber(double value) => FloatLiteral = value;
    public DynamicNumber(float value) => FloatLiteral = value;
    public DynamicNumber(decimal value) => FloatLiteral = (double)value;

    public DynamicNumber(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicNumber(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public double? NumericValue => IntLiteral.HasValue ? IntLiteral.Value : FloatLiteral;

    public static implicit operator DynamicNumber(int value) => new(value);
    public static implicit operator DynamicNumber(long value) => new(value);
    public static implicit operator DynamicNumber(double value) => new(value);
    public static implicit operator DynamicNumber(float value) => new(value);
    public static implicit operator DynamicNumber(decimal value) => new(value);
    public static implicit operator DynamicNumber(DataBinding binding) => new(binding);
    public static implicit operator DynamicNumber(FunctionCall call) => new(call);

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

    public override bool Equals(object? obj) => obj is DynamicNumber other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(IntLiteral, FloatLiteral, Binding, Call);
}

/// <summary>A2UI v0.9 dynamic boolean: literal <see cref="bool"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
public sealed class DynamicBoolean : IBuilderValue, IEquatable<DynamicBoolean>
{
    public bool? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicBoolean(bool value) => Literal = value;

    public DynamicBoolean(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicBoolean(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator DynamicBoolean(bool value) => new(value);
    public static implicit operator DynamicBoolean(DataBinding binding) => new(binding);
    public static implicit operator DynamicBoolean(FunctionCall call) => new(call);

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

    public bool Equals(DynamicBoolean? other) =>
        other is not null
        && Literal == other.Literal
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    public override bool Equals(object? obj) => obj is DynamicBoolean other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}

/// <summary>A2UI v0.9 dynamic string list: literal string list, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(DynamicStringList), nameof(Create))]
public sealed class DynamicStringList : IBuilderValue, IEnumerable<string>
{
    public IReadOnlyList<string>? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicStringList(IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Literal = values.ToList();
    }

    public DynamicStringList(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicStringList(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static DynamicStringList Create(ReadOnlySpan<string> values) => new(values.ToArray());

    public IEnumerator<string> GetEnumerator() => (Literal ?? []).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public static implicit operator DynamicStringList(string[] values) => new(values);
    public static implicit operator DynamicStringList(List<string> values) => new(values);
    public static implicit operator DynamicStringList(DataBinding binding) => new(binding);
    public static implicit operator DynamicStringList(FunctionCall call) => new(call);

    public JsonNode ToJsonNode() => ((IBuilderValue)this).ToJsonNode(null)!;

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (Literal is not null)
        {
            var arr = new JsonArray();
            foreach (var item in Literal)
            {
                arr.Add((JsonNode?)JsonValue.Create(item));
            }
            return arr;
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

    public static DynamicStringList FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonArray arr)
        {
            var items = new List<string>(arr.Count);
            foreach (var item in arr)
            {
                if (!BuilderSerializer.TryGetStrictString(item, out var s))
                {
                    throw new A2uiValidationError("Expected string element in DynamicStringList.");
                }
                items.Add(s);
            }
            return new DynamicStringList(items);
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("path"))
            {
                return new DynamicStringList(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new DynamicStringList(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected string array, DataBinding, or FunctionCall for DynamicStringList.");
    }
}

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

    public object Value => _raw;

    public static DynamicValue FromString(string value) => new(value ?? throw new ArgumentNullException(nameof(value)));
    public static DynamicValue FromInt64(long value) => new(value);
    public static DynamicValue FromDouble(double value) => new(value);
    public static DynamicValue FromBoolean(bool value) => new(value);
    public static DynamicValue FromArray(IEnumerable<DynamicValue> items) => new(items.ToList());
    public static DynamicValue FromJsonArray(JsonArray array) => new((JsonArray)array.DeepClone());
    public static DynamicValue FromJsonObject(JsonObject obj) => new((JsonObject)obj.DeepClone());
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
    public static implicit operator DynamicValue(JsonObject obj) => FromJsonObject(obj);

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

/// <summary>A2UI v0.9 accessibility attributes attached to components.</summary>
public sealed class AccessibilityAttributes : BuilderBaseModel, IEquatable<AccessibilityAttributes>
{
    public AccessibilityAttributes(
        DynamicString? label = null,
        DynamicString? description = null)
    {
        Label = label;
        Description = description;
    }

    [BuilderProperty("label", Order = 0)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("description", Order = 1)]
    public DynamicString? Description { get; set; }

    public static AccessibilityAttributes FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AccessibilityAttributes>(json, options);

    public bool Equals(AccessibilityAttributes? other) =>
        other is not null && Equals(Label, other.Label) && Equals(Description, other.Description);

    public override bool Equals(object? obj) => obj is AccessibilityAttributes other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Label, Description);
}

/// <summary>A2UI v0.9 server-side event dispatched by an <see cref="A2uiAction"/>.</summary>
public sealed class ActionEvent : BuilderBaseModel
{
    internal ActionEvent()
    {
        Name = string.Empty;
    }

    public ActionEvent(string name, IDictionary<string, DynamicValue>? context = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new A2uiValidationError("ActionEvent requires a non-empty 'name'.");
        }

        Name = name;
        Context = context is not null
            ? new Dictionary<string, DynamicValue>(context, StringComparer.Ordinal)
            : null;
    }

    [BuilderProperty("name", Required = true, Order = 0)]
    public string Name { get; set; }

    [BuilderProperty("context", Order = 1)]
    public Dictionary<string, DynamicValue>? Context { get; set; }

    public static ActionEvent FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ActionEvent>(json, options);
}

/// <summary>
/// A2UI v0.9 interaction handler dispatching either a server <see cref="Event"/> or a client
/// <see cref="FunctionCall"/> (mutually exclusive).
/// </summary>
public sealed class A2uiAction : BuilderBaseModel
{
    private A2uiAction()
    {
    }

    public A2uiAction(ActionEvent? @event = null, FunctionCall? functionCall = null)
    {
        Event = @event;
        FunctionCall = functionCall;
        Validate();
    }

    [BuilderProperty("event", Order = 0)]
    public ActionEvent? Event { get; set; }

    [BuilderProperty("functionCall", ValidationAliases = ["function_call"], Order = 1)]
    public FunctionCall? FunctionCall { get; set; }

    public static A2uiAction FromEvent(string name, IDictionary<string, DynamicValue>? context = null) =>
        new(@event: new ActionEvent(name, context));

    public static A2uiAction FromEvent(ActionEvent @event) => new(@event: @event);

    public static A2uiAction FromFunctionCall(FunctionCall functionCall) => new(functionCall: functionCall);

    public static implicit operator A2uiAction(ActionEvent @event) => FromEvent(@event);
    public static implicit operator A2uiAction(FunctionCall functionCall) => FromFunctionCall(functionCall);

    public override void Validate()
    {
        if ((Event is null) == (FunctionCall is null))
        {
            throw new A2uiValidationError("Action requires exactly one of 'event' or 'functionCall'.");
        }
    }

    public static A2uiAction FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<A2uiAction>(json, options);
}

/// <summary>A2UI v0.9 client-side validation rule applied to a checkable component.</summary>
public sealed class CheckRule : BuilderBaseModel
{
    internal CheckRule()
    {
        Condition = new DynamicBoolean(false);
        Message = string.Empty;
    }

    public CheckRule(DynamicBoolean condition, string message)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(message);
        Condition = condition;
        Message = message;
    }

    [BuilderProperty("condition", Required = true, Order = 0)]
    public DynamicBoolean Condition { get; set; }

    [BuilderProperty("message", Required = true, Order = 1)]
    public string Message { get; set; }

    public static CheckRule FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckRule>(json, options);
}

/// <summary>
/// A2UI v0.9 collection template binding repeating <see cref="Template"/> for each item
/// in the data model array at <see cref="Path"/>. Serializes to
/// <c>{"path": "...", "componentId": "..."}</c> during flattening.
/// </summary>
public sealed class DynamicChildList : BuilderBaseModel
{
    internal DynamicChildList()
    {
        Path = string.Empty;
        Template = null!;
    }

    public DynamicChildList(string path, ComponentBuilderNode template)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(template);
        Path = path;
        Template = template;
    }

    [BuilderProperty("path", ValidationAliases = ["data_model_path", "dataModelPath"], Required = true, Order = 0)]
    public string Path { get; set; }

    [ChildSlot]
    [BuilderProperty("componentId", ValidationAliases = ["template"], Required = true, Order = 1)]
    public ComponentBuilderNode Template { get; set; }

    public static DynamicChildList FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DynamicChildList>(json, options);
}

/// <summary>
/// A2UI v0.9 multi-child slot accepting either a static list of <see cref="ComponentBuilderNode"/>
/// children or a <see cref="DynamicChildList"/> collection template.
/// </summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(ChildList), nameof(Create))]
public sealed class ChildList : IBuilderValue, IEnumerable<ComponentBuilderNode>
{
    public IReadOnlyList<ComponentBuilderNode>? StaticChildren { get; }
    public DynamicChildList? Dynamic { get; }

    public ChildList(IEnumerable<ComponentBuilderNode> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        StaticChildren = children.ToList();
    }

    public ChildList(DynamicChildList dynamicChildren)
    {
        ArgumentNullException.ThrowIfNull(dynamicChildren);
        Dynamic = dynamicChildren;
    }

    public static ChildList Create(ReadOnlySpan<ComponentBuilderNode> children) => new(children.ToArray());

    public IEnumerator<ComponentBuilderNode> GetEnumerator() => (StaticChildren ?? []).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public static implicit operator ChildList(ComponentBuilderNode[] children) => new(children);
    public static implicit operator ChildList(List<ComponentBuilderNode> children) => new(children);
    public static implicit operator ChildList(DynamicChildList dynamicChildren) => new(dynamicChildren);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context)
    {
        if (Dynamic is not null)
        {
            return Dynamic.SerializeToJson(context);
        }

        var arr = new JsonArray();
        foreach (var child in StaticChildren!)
        {
            arr.Add(ComponentTreeFlattener.SerializeValue(child, context));
        }
        return arr;
    }

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
        if (Dynamic is not null)
        {
            Dynamic.ScanChildSlots(context);
            return;
        }

        foreach (var child in StaticChildren!)
        {
            ComponentTreeFlattener.EmitComponent(child, context);
        }
    }

    public static ChildList FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonArray arr)
        {
            var list = new List<ComponentBuilderNode>(arr.Count);
            for (var i = 0; i < arr.Count; i++)
            {
                var item = arr[i] ?? throw new A2uiValidationError($"ChildList[{i}] cannot be null.");
                list.Add(BuilderSerializer.DeserializeComponentNode(
                    item,
                    typeof(ComponentBuilderNode),
                    opts,
                    typeof(ChildList),
                    $"children[{i}]"));
            }
            return new ChildList(list);
        }

        if (node is JsonObject obj)
        {
            return new ChildList(DynamicChildList.FromJson(obj, opts));
        }

        throw new A2uiValidationError("Expected array of child components or DynamicChildList object.");
    }
}

// =============================================================================
// Protocol v0.9 Message Envelopes
// =============================================================================

/// <summary>A2UI v0.9 <c>createSurface</c> payload.</summary>
public sealed class CreateSurface : BuilderBaseModel
{
    internal CreateSurface()
    {
        SurfaceId = string.Empty;
        CatalogId = string.Empty;
    }

    public CreateSurface(
        string surfaceId,
        string catalogId,
        JsonObject? theme = null,
        bool? sendDataModel = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);
        SurfaceId = surfaceId;
        CatalogId = catalogId;
        Theme = theme is not null ? (JsonObject)theme.DeepClone() : null;
        SendDataModel = sendDataModel;
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    [BuilderProperty("catalogId", ValidationAliases = ["catalog_id"], Required = true, Order = 1)]
    public string CatalogId { get; set; }

    [BuilderProperty("theme", Order = 2)]
    public JsonObject? Theme { get; set; }

    [BuilderProperty("sendDataModel", ValidationAliases = ["send_data_model"], Order = 3)]
    public bool? SendDataModel { get; set; }

    public static CreateSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurface>(json, options);
}

/// <summary>A2UI v0.9 <c>createSurface</c> wire message envelope.</summary>
public sealed class CreateSurfaceMessage : BuilderBaseModel
{
    internal CreateSurfaceMessage()
    {
        CreateSurface = null!;
    }

    public CreateSurfaceMessage(CreateSurface createSurface, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(createSurface);
        Version = version;
        CreateSurface = createSurface;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    [BuilderProperty("createSurface", ValidationAliases = ["create_surface"], Required = true, Order = 1)]
    public CreateSurface CreateSurface { get; set; }

    public static CreateSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurfaceMessage>(json, options);
}

/// <summary>A2UI v0.9 <c>updateComponents</c> payload.</summary>
public sealed class UpdateComponents : BuilderBaseModel
{
    internal UpdateComponents()
    {
        SurfaceId = string.Empty;
        Components = [];
    }

    public UpdateComponents(string surfaceId, IReadOnlyList<JsonObject> components)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        ArgumentNullException.ThrowIfNull(components);
        SurfaceId = surfaceId;
        Components = components.Select(c => (JsonObject)c.DeepClone()).ToList();
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    [BuilderProperty("components", Required = true, Order = 1)]
    public IReadOnlyList<JsonObject> Components { get; set; }

    public static UpdateComponents FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateComponents>(json, options);
}

/// <summary>A2UI v0.9 <c>updateComponents</c> wire message envelope.</summary>
public sealed class UpdateComponentsMessage : BuilderBaseModel
{
    internal UpdateComponentsMessage()
    {
        UpdateComponents = null!;
    }

    public UpdateComponentsMessage(UpdateComponents updateComponents, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(updateComponents);
        Version = version;
        UpdateComponents = updateComponents;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    [BuilderProperty("updateComponents", ValidationAliases = ["update_components"], Required = true, Order = 1)]
    public UpdateComponents UpdateComponents { get; set; }

    public static UpdateComponentsMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateComponentsMessage>(json, options);
}

/// <summary>A2UI v0.9 <c>updateDataModel</c> payload.</summary>
public sealed class UpdateDataModel : BuilderBaseModel
{
    internal UpdateDataModel()
    {
        SurfaceId = string.Empty;
    }

    public UpdateDataModel(string surfaceId, string? path = null, JsonNode? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
        Path = path;
        Value = value?.DeepClone();
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    [BuilderProperty("path", Order = 1)]
    public string? Path { get; set; }

    [BuilderProperty("value", Order = 2)]
    public JsonNode? Value { get; set; }

    public static UpdateDataModel FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModel>(json, options);
}

/// <summary>A2UI v0.9 <c>updateDataModel</c> wire message envelope.</summary>
public sealed class UpdateDataModelMessage : BuilderBaseModel
{
    internal UpdateDataModelMessage()
    {
        UpdateDataModel = null!;
    }

    public UpdateDataModelMessage(UpdateDataModel updateDataModel, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(updateDataModel);
        Version = version;
        UpdateDataModel = updateDataModel;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    [BuilderProperty("updateDataModel", ValidationAliases = ["update_data_model"], Required = true, Order = 1)]
    public UpdateDataModel UpdateDataModel { get; set; }

    public static UpdateDataModelMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModelMessage>(json, options);
}

/// <summary>A2UI v0.9 <c>deleteSurface</c> payload.</summary>
public sealed class DeleteSurface : BuilderBaseModel
{
    internal DeleteSurface()
    {
        SurfaceId = string.Empty;
    }

    public DeleteSurface(string surfaceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    public static DeleteSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurface>(json, options);
}

/// <summary>A2UI v0.9 <c>deleteSurface</c> wire message envelope.</summary>
public sealed class DeleteSurfaceMessage : BuilderBaseModel
{
    internal DeleteSurfaceMessage()
    {
        DeleteSurface = null!;
    }

    public DeleteSurfaceMessage(DeleteSurface deleteSurface, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(deleteSurface);
        Version = version;
        DeleteSurface = deleteSurface;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    [BuilderProperty("deleteSurface", ValidationAliases = ["delete_surface"], Required = true, Order = 1)]
    public DeleteSurface DeleteSurface { get; set; }

    public static DeleteSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurfaceMessage>(json, options);
}
