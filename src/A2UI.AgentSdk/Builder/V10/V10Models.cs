using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Exceptions;

namespace A2UI.AgentSdk.Builder.V10;

/// <summary>
/// Base class for A2UI Protocol v1.0 component builders with <c>@</c>-prefixed envelope attributes
/// (<c>@catalogId</c>, <c>@accessibility</c>, <c>@metadata</c>).
/// Matches upstream <c>a2ui.builder.v1_0.models.ComponentBuilderNode</c>.
/// </summary>
public abstract class ComponentBuilderNode
    : A2UI.AgentSdk.Builder.ComponentBuilderNode,
      ICustomPropertySerializer,
      ICustomPropertyDeserializer
{
    private Dictionary<string, JsonNode?>? _extensions;

    protected ComponentBuilderNode()
    {
        var defaultCid = DefaultCatalogId
            ?? GetType().GetCustomAttribute<DefaultCatalogIdAttribute>(inherit: true)?.CatalogId;
        if (!string.IsNullOrEmpty(defaultCid))
        {
            CatalogId = defaultCid;
        }
    }

    /// <summary>
    /// Optional class-level default catalog ID override for custom v1.0 catalog subclasses
    /// (alternative to <see cref="DefaultCatalogIdAttribute"/>).
    /// </summary>
    [BuilderIgnore]
    protected virtual string? DefaultCatalogId => null;

    /// <summary>Optional per-component catalog override, serialized as <c>@catalogId</c>.</summary>
    [BuilderProperty("@catalogId", ValidationAliases = ["catalogId", "catalog_id"], Order = -50)]
    public string? CatalogId { get; set; }

    /// <summary>Optional accessibility attributes, serialized as <c>@accessibility</c>.</summary>
    [BuilderProperty("@accessibility", ValidationAliases = ["accessibility"], Order = -49)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>
    /// Optional vendor extension map (keys must be valid UAX #31 Unicode identifiers),
    /// serialized under <c>@metadata.extensions</c>.
    /// </summary>
    [BuilderProperty("@metadata", ValidationAliases = ["metadata", "extensions"], Order = -48)]
    public Dictionary<string, JsonNode?>? Extensions
    {
        get => _extensions;
        set => _extensions = ValidateAndCloneExtensions(value);
    }

    /// <summary>
    /// Gets or sets the component's metadata envelope (<c>{"extensions": {...}}</c>),
    /// validating UAX #31 extension keys on assignment.
    /// </summary>
    [BuilderIgnore]
    public JsonObject? Metadata
    {
        get => _extensions is null ? null : new JsonObject { ["extensions"] = ExtensionsToJsonObject(_extensions) };
        set
        {
            if (value is null)
            {
                _extensions = null;
                return;
            }

            Uax31.ValidateMetadata(value, "@metadata");
            if (value.TryGetPropertyValue("extensions", out var extNode) && extNode is JsonObject extObj && extObj.Count > 0)
            {
                _extensions = JsonObjectToExtensions(extObj);
            }
            else
            {
                _extensions = null;
            }
        }
    }

    /// <summary>Attaches or updates a single UAX #31 extension key on this component.</summary>
    internal void SetExtension(string key, JsonNode? value)
    {
        ValidateExtensionKey(key);
        var updated = _extensions is not null
            ? new Dictionary<string, JsonNode?>(_extensions, StringComparer.Ordinal)
            : new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        updated[key] = value?.DeepClone();
        _extensions = updated;
    }

    /// <summary>Attaches or updates a single UAX #31 extension key from a CLR value.</summary>
    internal void SetExtension(string key, object? value) =>
        SetExtension(key, ComponentTreeFlattener.SerializeValue(value, null));

    bool ICustomPropertySerializer.TrySerializeProperty(
        string wireName,
        object value,
        FlattenContext? context,
        out JsonNode? node)
    {
        if (string.Equals(wireName, "@metadata", StringComparison.Ordinal) &&
            value is Dictionary<string, JsonNode?> ext)
        {
            node = new JsonObject
            {
                ["extensions"] = ExtensionsToJsonObject(ext),
            };
            return true;
        }

        node = null;
        return false;
    }

    bool ICustomPropertyDeserializer.TryDeserializeProperty(
        string inputKey,
        string wireName,
        JsonNode? node,
        BuilderValidationOptions options)
    {
        if (!string.Equals(wireName, "@metadata", StringComparison.Ordinal))
        {
            return false;
        }

        if (node is null)
        {
            _extensions = null;
            return true;
        }

        if (string.Equals(inputKey, "extensions", StringComparison.Ordinal))
        {
            if (node is not JsonObject rawExt)
            {
                throw new A2uiValidationError("Expected JSON object for 'extensions'.");
            }

            _extensions = JsonObjectToExtensions(rawExt);
            return true;
        }

        // "@metadata" or legacy "metadata"
        if (node is not JsonObject metaObj)
        {
            throw new A2uiValidationError($"Expected JSON object for '{inputKey}'.");
        }

        Uax31.ValidateMetadata(metaObj, inputKey);
        if (metaObj.TryGetPropertyValue("extensions", out var extNode) && extNode is JsonObject extObj)
        {
            _extensions = JsonObjectToExtensions(extObj);
        }
        else
        {
            _extensions = null;
        }

        return true;
    }

    internal static void ValidateExtensionKey(string key)
    {
        if (!Uax31.IsValidIdentifier(key))
        {
            throw new A2uiValidationError(
                $"Extension keys must be valid Unicode identifiers (UAX #31); invalid key '{key}'.");
        }
    }

    internal static Dictionary<string, JsonNode?>? ValidateAndCloneExtensions(IDictionary<string, JsonNode?>? source)
    {
        if (source is null)
        {
            return null;
        }

        var copy = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var (k, v) in source)
        {
            ValidateExtensionKey(k);
            copy[k] = v?.DeepClone();
        }
        return copy;
    }

    internal static Dictionary<string, JsonNode?> JsonObjectToExtensions(JsonObject obj)
    {
        var copy = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var (k, v) in obj)
        {
            ValidateExtensionKey(k);
            copy[k] = v?.DeepClone();
        }
        return copy;
    }

    internal static JsonObject ExtensionsToJsonObject(IDictionary<string, JsonNode?> ext)
    {
        var obj = new JsonObject();
        foreach (var (k, v) in ext)
        {
            obj[k] = v?.DeepClone();
        }
        return obj;
    }
}

/// <summary>Fluent typed extension methods for v1.0 <see cref="ComponentBuilderNode"/> instances.</summary>
public static class ComponentBuilderNodeExtensions
{
    public static TNode WithExtension<TNode>(this TNode node, string key, JsonNode? value)
        where TNode : ComponentBuilderNode
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetExtension(key, value);
        return node;
    }

    public static TNode WithExtension<TNode>(this TNode node, string key, object? value)
        where TNode : ComponentBuilderNode
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetExtension(key, value);
        return node;
    }
}

/// <summary>
/// A2UI v1.0 two-way data model binding serializing to <c>{"@path": "..."}</c>.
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

    [BuilderProperty("@path", Required = true)]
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
/// A2UI v1.0 function call serializing to <c>{"@call": "...", "args": {...}}</c>.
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
        string? catalogId = null)
    {
        if (string.IsNullOrWhiteSpace(call))
        {
            throw new A2uiValidationError("FunctionCall requires a non-empty '@call' name.");
        }

        Call = call;
        Args = args is not null ? new Dictionary<string, DynamicValue>(args, StringComparer.Ordinal) : null;
        CatalogId = catalogId;
    }

    [BuilderProperty("@call", Required = true, Order = 0)]
    public string Call { get; set; }

    [BuilderProperty("args", Order = 1)]
    public Dictionary<string, DynamicValue>? Args { get; set; }

    [BuilderProperty("catalogId", ValidationAliases = ["catalog_id"], Order = 2)]
    public string? CatalogId { get; set; }

    public static FunctionCall FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<FunctionCall>(json, options);

    public bool Equals(FunctionCall? other) =>
        other is not null && JsonNode.DeepEquals(ToJsonObject(), other.ToJsonObject());

    public override bool Equals(object? obj) => obj is FunctionCall other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Call);
}

/// <summary>A2UI v1.0 dynamic string: literal <see cref="string"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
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
        if (Literal is not null) return JsonValue.Create(Literal);
        if (Binding is not null) return Binding.SerializeToJson(context);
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

    public bool Equals(DynamicString? other) =>
        other is not null
        && string.Equals(Literal, other.Literal, StringComparison.Ordinal)
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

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

/// <summary>A2UI v1.0 dynamic number: literal number, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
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
        if (IntLiteral.HasValue) return JsonValue.Create(IntLiteral.Value);
        if (FloatLiteral.HasValue) return JsonValue.Create(FloatLiteral.Value);
        if (Binding is not null) return Binding.SerializeToJson(context);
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

    public bool Equals(DynamicNumber? other) =>
        other is not null
        && IntLiteral == other.IntLiteral
        && Nullable.Equals(FloatLiteral, other.FloatLiteral)
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    public override bool Equals(object? obj) => obj is DynamicNumber other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(IntLiteral, FloatLiteral, Binding, Call);
}

/// <summary>A2UI v1.0 dynamic boolean: literal <see cref="bool"/>, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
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
        if (Literal.HasValue) return JsonValue.Create(Literal.Value);
        if (Binding is not null) return Binding.SerializeToJson(context);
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

    public bool Equals(DynamicBoolean? other) =>
        other is not null
        && Literal == other.Literal
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    public override bool Equals(object? obj) => obj is DynamicBoolean other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}

/// <summary>A2UI v1.0 dynamic string list: literal string list, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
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

        if (Binding is not null) return Binding.SerializeToJson(context);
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
            if (obj.ContainsKey("@path"))
            {
                return new DynamicStringList(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new DynamicStringList(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected string array, DataBinding (@path), or FunctionCall (@call) for DynamicStringList.");
    }
}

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

/// <summary>Controls screen reader announcements for dynamic updates (WAI-ARIA <c>aria-live</c>).</summary>
public enum AccessibilityLive
{
    [BuilderEnumValue("off")] Off,
    [BuilderEnumValue("polite")] Polite,
    [BuilderEnumValue("assertive")] Assertive,
}

/// <summary>A2UI v1.0 accessibility attributes attached to components under <c>@accessibility</c>.</summary>
public sealed class AccessibilityAttributes : BuilderBaseModel, IEquatable<AccessibilityAttributes>
{
    public AccessibilityAttributes(
        DynamicString? label = null,
        DynamicString? description = null,
        OpenEnum<AccessibilityLive>? live = null,
        DynamicBoolean? hidden = null)
    {
        Label = label;
        Description = description;
        Live = live;
        Hidden = hidden;
    }

    [BuilderProperty("label", Order = 0)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("description", Order = 1)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("live", Order = 2)]
    public OpenEnum<AccessibilityLive>? Live { get; set; }

    [BuilderProperty("hidden", Order = 3)]
    public DynamicBoolean? Hidden { get; set; }

    public static AccessibilityAttributes FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AccessibilityAttributes>(json, options);

    public bool Equals(AccessibilityAttributes? other) =>
        other is not null
        && Equals(Label, other.Label)
        && Equals(Description, other.Description)
        && Nullable.Equals(Live, other.Live)
        && Equals(Hidden, other.Hidden);

    public override bool Equals(object? obj) => obj is AccessibilityAttributes other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Label, Description, Live, Hidden);
}

/// <summary>A2UI v1.0 agent-side event dispatched by an <see cref="A2uiAction"/>.</summary>
public sealed class ActionEvent : BuilderBaseModel
{
    internal ActionEvent()
    {
        Name = string.Empty;
    }

    public ActionEvent(
        string name,
        IDictionary<string, DynamicValue>? context = null,
        DynamicString? userMessage = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new A2uiValidationError("ActionEvent requires a non-empty 'name'.");
        }

        Name = name;
        UserMessage = userMessage;
        Context = context is not null
            ? new Dictionary<string, DynamicValue>(context, StringComparer.Ordinal)
            : null;
    }

    [BuilderProperty("name", Required = true, Order = 0)]
    public string Name { get; set; }

    [BuilderProperty("userMessage", ValidationAliases = ["user_message"], Order = 1)]
    public DynamicString? UserMessage { get; set; }

    [BuilderProperty("context", Order = 2)]
    public Dictionary<string, DynamicValue>? Context { get; set; }

    public static ActionEvent FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<ActionEvent>(json, options);
}

/// <summary>
/// A2UI v1.0 interaction handler dispatching either an agent <see cref="Event"/> or a
/// renderer/agent <see cref="FunctionCall"/> (mutually exclusive).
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

    public static A2uiAction FromEvent(
        string name,
        IDictionary<string, DynamicValue>? context = null,
        DynamicString? userMessage = null) =>
        new(@event: new ActionEvent(name, context, userMessage));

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

/// <summary>Condition expression for a v1.0 <see cref="CheckRule"/>: <see cref="DataBinding"/> or <see cref="FunctionCall"/>.</summary>
public sealed class CheckCondition : IBuilderValue
{
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public CheckCondition(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public CheckCondition(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator CheckCondition(DataBinding binding) => new(binding);
    public static implicit operator CheckCondition(FunctionCall call) => new(call);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context) =>
        Binding is not null ? Binding.SerializeToJson(context) : Call!.SerializeToJson(context);

    void IBuilderValue.ScanChildSlots(FlattenContext context)
    {
    }

    public static CheckCondition FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("@path"))
            {
                return new CheckCondition(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new CheckCondition(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError("Expected DataBinding (@path) or FunctionCall (@call) for v1.0 CheckRule.condition.");
    }
}

/// <summary>A2UI v1.0 validation check rule applied to a checkable component under <c>@checks</c>.</summary>
public sealed class CheckRule : BuilderBaseModel
{
    internal CheckRule()
    {
        Condition = null!;
    }

    public CheckRule(CheckCondition condition, string? message = null)
    {
        ArgumentNullException.ThrowIfNull(condition);
        Condition = condition;
        Message = message;
    }

    [BuilderProperty("condition", Required = true, Order = 0)]
    public CheckCondition Condition { get; set; }

    [BuilderProperty("message", Order = 1)]
    public string? Message { get; set; }

    public static CheckRule FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CheckRule>(json, options);
}

/// <summary>
/// A2UI v1.0 collection template binding repeating <see cref="Template"/> for each item
/// in the data model array at <see cref="Path"/>.
/// </summary>
public sealed class DynamicChildList : BuilderBaseModel
{
    internal DynamicChildList()
    {
        Path = string.Empty;
        Template = null!;
    }

    public DynamicChildList(string path, A2UI.AgentSdk.Builder.ComponentBuilderNode template)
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
    public A2UI.AgentSdk.Builder.ComponentBuilderNode Template { get; set; }

    public static DynamicChildList FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DynamicChildList>(json, options);
}

/// <summary>
/// A2UI v1.0 multi-child slot accepting either a static list of child components
/// or a <see cref="DynamicChildList"/> collection template.
/// </summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(ChildList), nameof(Create))]
public sealed class ChildList : IBuilderValue, IEnumerable<A2UI.AgentSdk.Builder.ComponentBuilderNode>
{
    public IReadOnlyList<A2UI.AgentSdk.Builder.ComponentBuilderNode>? StaticChildren { get; }
    public DynamicChildList? Dynamic { get; }

    public ChildList(IEnumerable<A2UI.AgentSdk.Builder.ComponentBuilderNode> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        StaticChildren = children.ToList();
    }

    public ChildList(DynamicChildList dynamicChildren)
    {
        ArgumentNullException.ThrowIfNull(dynamicChildren);
        Dynamic = dynamicChildren;
    }

    public static ChildList Create(ReadOnlySpan<A2UI.AgentSdk.Builder.ComponentBuilderNode> children) =>
        new(children.ToArray());

    public IEnumerator<A2UI.AgentSdk.Builder.ComponentBuilderNode> GetEnumerator() =>
        (StaticChildren ?? []).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public static implicit operator ChildList(A2UI.AgentSdk.Builder.ComponentBuilderNode[] children) => new(children);
    public static implicit operator ChildList(List<A2UI.AgentSdk.Builder.ComponentBuilderNode> children) => new(children);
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
            var list = new List<A2UI.AgentSdk.Builder.ComponentBuilderNode>(arr.Count);
            for (var i = 0; i < arr.Count; i++)
            {
                var item = arr[i] ?? throw new A2uiValidationError($"ChildList[{i}] cannot be null.");
                list.Add(BuilderSerializer.DeserializeComponentNode(
                    item,
                    typeof(A2UI.AgentSdk.Builder.ComponentBuilderNode),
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
// Protocol v1.0 Message Envelopes & Surface Extensions
// =============================================================================

/// <summary>Surface-level metadata envelope carrying validated UAX #31 <c>extensions</c>.</summary>
public sealed class CreateSurfaceMetadata : BuilderBaseModel, ICustomPropertyDeserializer
{
    private Dictionary<string, JsonNode?>? _extensions;

    public CreateSurfaceMetadata(IDictionary<string, JsonNode?>? extensions = null)
    {
        Extensions = extensions is not null
            ? new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal)
            : null;
    }

    [BuilderProperty("extensions", Order = 0)]
    public Dictionary<string, JsonNode?>? Extensions
    {
        get => _extensions;
        set => _extensions = ComponentBuilderNode.ValidateAndCloneExtensions(value);
    }

    bool ICustomPropertyDeserializer.TryDeserializeProperty(
        string inputKey,
        string wireName,
        JsonNode? node,
        BuilderValidationOptions options)
    {
        if (string.Equals(wireName, "extensions", StringComparison.Ordinal))
        {
            if (node is null)
            {
                _extensions = null;
                return true;
            }

            if (node is not JsonObject extObj)
            {
                throw new A2uiValidationError("Expected JSON object for 'extensions'.");
            }

            _extensions = ComponentBuilderNode.JsonObjectToExtensions(extObj);
            return true;
        }

        return false;
    }

    public static CreateSurfaceMetadata FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurfaceMetadata>(json, options);
}

/// <summary>A2UI v1.0 <c>createSurface</c> payload.</summary>
public sealed class CreateSurface : BuilderBaseModel
{
    internal CreateSurface()
    {
        SurfaceId = string.Empty;
    }

    public CreateSurface(
        string surfaceId,
        string? catalogId = null,
        bool? sendDataModel = null,
        IReadOnlyList<JsonObject>? components = null,
        JsonObject? dataModel = null,
        CreateSurfaceMetadata? metadata = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
        CatalogId = catalogId;
        SendDataModel = sendDataModel;
        Components = components?.Select(c => (JsonObject)c.DeepClone()).ToList();
        DataModel = dataModel is not null ? (JsonObject)dataModel.DeepClone() : null;
        Metadata = metadata;
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    [BuilderProperty("catalogId", ValidationAliases = ["catalog_id"], Order = 1)]
    public string? CatalogId { get; set; }

    [BuilderProperty("sendDataModel", ValidationAliases = ["send_data_model"], Order = 2)]
    public bool? SendDataModel { get; set; }

    [BuilderProperty("components", Order = 3)]
    public IReadOnlyList<JsonObject>? Components { get; set; }

    [BuilderProperty("dataModel", ValidationAliases = ["data_model"], Order = 4)]
    public JsonObject? DataModel { get; set; }

    [BuilderProperty("metadata", Order = 5)]
    public CreateSurfaceMetadata? Metadata { get; set; }

    public CreateSurface CloneWithMetadata(CreateSurfaceMetadata? metadata) =>
        new(
            SurfaceId,
            CatalogId,
            SendDataModel,
            Components,
            DataModel,
            metadata is not null ? new CreateSurfaceMetadata(metadata.Extensions) : null);

    public static CreateSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurface>(json, options);
}

/// <summary>A2UI v1.0 <c>createSurface</c> wire message envelope.</summary>
public sealed class CreateSurfaceMessage : BuilderBaseModel
{
    internal CreateSurfaceMessage()
    {
        CreateSurface = null!;
    }

    public CreateSurfaceMessage(CreateSurface createSurface, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(createSurface);
        Version = version;
        CreateSurface = createSurface;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    [BuilderProperty("createSurface", ValidationAliases = ["create_surface"], Required = true, Order = 1)]
    public CreateSurface CreateSurface { get; set; }

    public static CreateSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurfaceMessage>(json, options);
}

/// <summary>A2UI v1.0 <c>updateComponents</c> payload.</summary>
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

/// <summary>A2UI v1.0 <c>updateComponents</c> wire message envelope.</summary>
public sealed class UpdateComponentsMessage : BuilderBaseModel
{
    internal UpdateComponentsMessage()
    {
        UpdateComponents = null!;
    }

    public UpdateComponentsMessage(UpdateComponents updateComponents, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(updateComponents);
        Version = version;
        UpdateComponents = updateComponents;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    [BuilderProperty("updateComponents", ValidationAliases = ["update_components"], Required = true, Order = 1)]
    public UpdateComponents UpdateComponents { get; set; }

    public static UpdateComponentsMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateComponentsMessage>(json, options);
}

/// <summary>A2UI v1.0 <c>updateDataModel</c> payload.</summary>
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

    internal override JsonObject SerializeToJson(FlattenContext? context)
    {
        var obj = new JsonObject
        {
            ["surfaceId"] = SurfaceId,
        };
        if (Path is not null)
        {
            obj["path"] = Path;
        }
        // In v1.0, value is required (explicit null signals key deletion).
        obj["value"] = Value?.DeepClone();
        return obj;
    }

    public static UpdateDataModel FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModel>(json, options);
}

/// <summary>A2UI v1.0 <c>updateDataModel</c> wire message envelope.</summary>
public sealed class UpdateDataModelMessage : BuilderBaseModel
{
    internal UpdateDataModelMessage()
    {
        UpdateDataModel = null!;
    }

    public UpdateDataModelMessage(UpdateDataModel updateDataModel, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(updateDataModel);
        Version = version;
        UpdateDataModel = updateDataModel;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    [BuilderProperty("updateDataModel", ValidationAliases = ["update_data_model"], Required = true, Order = 1)]
    public UpdateDataModel UpdateDataModel { get; set; }

    public static UpdateDataModelMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModelMessage>(json, options);
}

/// <summary>A2UI v1.0 <c>deleteSurface</c> payload.</summary>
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

/// <summary>A2UI v1.0 <c>deleteSurface</c> wire message envelope.</summary>
public sealed class DeleteSurfaceMessage : BuilderBaseModel
{
    internal DeleteSurfaceMessage()
    {
        DeleteSurface = null!;
    }

    public DeleteSurfaceMessage(DeleteSurface deleteSurface, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(deleteSurface);
        Version = version;
        DeleteSurface = deleteSurface;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    [BuilderProperty("deleteSurface", ValidationAliases = ["delete_surface"], Required = true, Order = 1)]
    public DeleteSurface DeleteSurface { get; set; }

    public static DeleteSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurfaceMessage>(json, options);
}

/// <summary>
/// Helpers for attaching validated <c>metadata.extensions</c> to v1.0 <c>createSurface</c> messages
/// (matches upstream <c>set_surface_extensions</c>).
/// </summary>
public static class SurfaceExtensions
{
    /// <summary>
    /// Returns a new list of typed v1.0 message envelopes with <c>metadata.extensions</c> updated
    /// on matching <see cref="CreateSurfaceMessage"/> entries.
    /// </summary>
    public static List<BuilderBaseModel> SetSurfaceExtensions(
        IEnumerable<BuilderBaseModel> messages,
        IDictionary<string, JsonNode?>? extensions,
        string? surfaceId = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var validatedMeta = extensions is { Count: > 0 }
            ? new CreateSurfaceMetadata(extensions)
            : null;

        var result = new List<BuilderBaseModel>();
        foreach (var msg in messages)
        {
            if (msg is CreateSurfaceMessage csm &&
                (surfaceId is null || string.Equals(csm.CreateSurface.SurfaceId, surfaceId, StringComparison.Ordinal)))
            {
                result.Add(new CreateSurfaceMessage(csm.CreateSurface.CloneWithMetadata(validatedMeta), csm.Version));
            }
            else
            {
                result.Add(msg);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns a new list of raw wire message <see cref="JsonObject"/>s with <c>metadata.extensions</c>
    /// updated on matching <c>createSurface</c> messages.
    /// </summary>
    public static List<JsonObject> SetSurfaceExtensions(
        IEnumerable<JsonObject> messages,
        IDictionary<string, JsonNode?>? extensions,
        string? surfaceId = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var validatedMeta = extensions is { Count: > 0 }
            ? new CreateSurfaceMetadata(extensions)
            : null;

        var result = new List<JsonObject>();
        foreach (var msg in messages)
        {
            if (msg["createSurface"] is JsonObject cs &&
                (surfaceId is null || string.Equals(cs["surfaceId"]?.GetValue<string>(), surfaceId, StringComparison.Ordinal)))
            {
                var copy = (JsonObject)msg.DeepClone();
                var csCopy = (JsonObject)copy["createSurface"]!;
                if (validatedMeta?.Extensions is { Count: > 0 })
                {
                    csCopy["metadata"] = new JsonObject
                    {
                        ["extensions"] = ComponentBuilderNode.ExtensionsToJsonObject(validatedMeta.Extensions),
                    };
                }
                else
                {
                    csCopy.Remove("metadata");
                }
                result.Add(copy);
            }
            else
            {
                result.Add((JsonObject)msg.DeepClone());
            }
        }

        return result;
    }
}
