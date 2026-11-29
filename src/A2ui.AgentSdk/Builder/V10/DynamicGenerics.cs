using System.Collections;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 dynamic enum: literal <typeparamref name="TEnum"/> (or <see cref="OpenEnum{TEnum}"/>),
/// <see cref="DataBinding"/> (<c>{"@path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"@call": "..."}</c>).
/// </summary>
public sealed class DynamicEnum<TEnum> : BuilderUnionValue, IEquatable<DynamicEnum<TEnum>>
    where TEnum : struct, Enum
{
    public OpenEnum<TEnum>? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicEnum(TEnum value) => Literal = value;

    public DynamicEnum(OpenEnum<TEnum> value) => Literal = value;

    public DynamicEnum(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicEnum(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator DynamicEnum<TEnum>(TEnum value) => new(value);
    public static implicit operator DynamicEnum<TEnum>(OpenEnum<TEnum> value) => new(value);
    public static implicit operator DynamicEnum<TEnum>(string value) => new(OpenEnum<TEnum>.Parse(value, allowUnknown: false));
    public static implicit operator DynamicEnum<TEnum>(DataBinding binding) => new(binding);
    public static implicit operator DynamicEnum<TEnum>(FunctionCall call) => new(call);

    protected override object? GetInnerValue() =>
        Literal.HasValue ? Literal.Value : Binding is not null ? Binding : Call;

    public static DynamicEnum<TEnum> FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (BuilderSerializer.TryGetStrictString(node, out var s))
        {
            return new DynamicEnum<TEnum>(OpenEnum<TEnum>.Parse(s, opts.AllowOpenEnums));
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("@path"))
            {
                return new DynamicEnum<TEnum>(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new DynamicEnum<TEnum>(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError(
            $"Expected {typeof(TEnum).Name} string, DataBinding (@path), or FunctionCall (@call) for DynamicEnum<{typeof(TEnum).Name}>.");
    }

    public bool Equals(DynamicEnum<TEnum>? other) =>
        other is not null
        && Nullable.Equals(Literal, other.Literal)
        && Equals(Binding, other.Binding)
        && Equals(Call, other.Call);

    public override bool Equals(object? obj) => obj switch
    {
        DynamicEnum<TEnum> other => Equals(other),
        TEnum enumVal => Literal.HasValue && Literal.Value.Equals(enumVal),
        OpenEnum<TEnum> openVal => Literal.HasValue && Literal.Value.Equals(openVal),
        string s => Literal.HasValue && string.Equals(Literal.Value.Value, s, StringComparison.Ordinal),
        DataBinding b => Binding is not null && Binding.Equals(b),
        FunctionCall f => Call is not null && Call.Equals(f),
        _ => false,
    };

    public override int GetHashCode() => HashCode.Combine(Literal, Binding, Call);
}

/// <summary>
/// A2UI v1.0 dynamic structured object: strongly-typed <typeparamref name="TModel"/>,
/// <see cref="DataBinding"/> (<c>{"@path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"@call": "..."}</c>).
/// </summary>
public sealed class DynamicObject<TModel> : BuilderUnionValue
    where TModel : BuilderBaseModel
{
    public TModel? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicObject(TModel value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Literal = value;
    }

    public DynamicObject(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicObject(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public static implicit operator DynamicObject<TModel>(TModel value) => new(value);
    public static implicit operator DynamicObject<TModel>(DataBinding binding) => new(binding);
    public static implicit operator DynamicObject<TModel>(FunctionCall call) => new(call);

    protected override object? GetInnerValue() =>
        Literal is not null ? Literal : Binding is not null ? Binding : Call;

    public static DynamicObject<TModel> FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("@path") && obj.Count == 1)
            {
                return new DynamicObject<TModel>(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new DynamicObject<TModel>(FunctionCall.FromJson(obj, opts));
            }

            return new DynamicObject<TModel>(BuilderBaseModel.FromJson<TModel>(obj, opts));
        }

        throw new A2uiValidationError(
            $"Expected {typeof(TModel).Name} object, DataBinding (@path), or FunctionCall (@call) for DynamicObject<{typeof(TModel).Name}>.");
    }
}

/// <summary>Collection builder enabling C# collection expressions for <see cref="DynamicList{TItem}"/>.</summary>
public static class DynamicListBuilder
{
    public static DynamicList<TItem> Create<TItem>(ReadOnlySpan<TItem> items) => new(items.ToArray());
}

/// <summary>
/// A2UI v1.0 dynamic typed array: literal list of <typeparamref name="TItem"/>,
/// <see cref="DataBinding"/> (<c>{"@path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"@call": "..."}</c>).
/// </summary>
[CollectionBuilder(typeof(DynamicListBuilder), nameof(DynamicListBuilder.Create))]
public sealed class DynamicList<TItem> : BuilderUnionValue, IEnumerable<TItem>
{
    public IReadOnlyList<TItem>? Literal { get; }
    public DataBinding? Binding { get; }
    public FunctionCall? Call { get; }

    public DynamicList(IEnumerable<TItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Literal = items.ToList();
    }

    public DynamicList(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    public DynamicList(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    public IEnumerator<TItem> GetEnumerator() => (Literal ?? []).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public static implicit operator DynamicList<TItem>(TItem[] items) => new(items);
    public static implicit operator DynamicList<TItem>(List<TItem> items) => new(items);
    public static implicit operator DynamicList<TItem>(DataBinding binding) => new(binding);
    public static implicit operator DynamicList<TItem>(FunctionCall call) => new(call);

    protected override object? GetInnerValue() =>
        Literal is not null ? Literal : Binding is not null ? Binding : Call;

    public static DynamicList<TItem> FromJson(JsonNode? node, BuilderValidationOptions? options = null)
    {
        var opts = options ?? BuilderValidationOptions.Strict;
        if (node is JsonArray arr)
        {
            var items = new List<TItem>(arr.Count);
            for (var i = 0; i < arr.Count; i++)
            {
                var converted = BuilderSerializer.ConvertJsonNode(
                    arr[i],
                    typeof(TItem),
                    opts,
                    typeof(DynamicList<TItem>),
                    $"items[{i}]");
                items.Add((TItem)converted!);
            }

            return new DynamicList<TItem>(items);
        }

        if (node is JsonObject obj)
        {
            if (obj.ContainsKey("@path"))
            {
                return new DynamicList<TItem>(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("@call"))
            {
                return new DynamicList<TItem>(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError(
            $"Expected array of {typeof(TItem).Name}, DataBinding (@path), or FunctionCall (@call) for DynamicList<{typeof(TItem).Name}>.");
    }
}
