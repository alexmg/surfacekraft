using System.Collections;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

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
