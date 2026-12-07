using System.Collections;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>
/// A2UI v0.9 dynamic typed array: literal list of <typeparamref name="TItem"/>,
/// <see cref="DataBinding"/> (<c>{"path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"call": "..."}</c>).
/// </summary>
/// <typeparam name="TItem">The element type of the list.</typeparam>
[CollectionBuilder(typeof(DynamicListBuilder), nameof(DynamicListBuilder.Create))]
public sealed class DynamicList<TItem> : BuilderUnionValue, IEnumerable<TItem>
{
    /// <summary>The literal list of items, if this instance holds a literal array.</summary>
    public IReadOnlyList<TItem>? Literal { get; }

    /// <summary>The data binding, if this instance is bound to the data model.</summary>
    public DataBinding? Binding { get; }

    /// <summary>The client-side function call, if this instance is computed dynamically.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a <see cref="DynamicList{TItem}"/> from a literal sequence of items.</summary>
    /// <param name="items">The literal items.</param>
    public DynamicList(IEnumerable<TItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Literal = items.ToList();
    }

    /// <summary>Initializes a <see cref="DynamicList{TItem}"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public DynamicList(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a <see cref="DynamicList{TItem}"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The client-side function call returning an array.</param>
    public DynamicList(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <inheritdoc />
    public IEnumerator<TItem> GetEnumerator() => (Literal ?? []).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Implicitly converts an array of <typeparamref name="TItem"/> to a <see cref="DynamicList{TItem}"/>.</summary>
    /// <param name="items">The literal items.</param>
    public static implicit operator DynamicList<TItem>(TItem[] items) => new(items);

    /// <summary>Implicitly converts a <see cref="List{T}"/> of <typeparamref name="TItem"/> to a <see cref="DynamicList{TItem}"/>.</summary>
    /// <param name="items">The literal items.</param>
    public static implicit operator DynamicList<TItem>(List<TItem> items) => new(items);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicList{TItem}"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public static implicit operator DynamicList<TItem>(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicList{TItem}"/>.</summary>
    /// <param name="call">The client-side function call.</param>
    public static implicit operator DynamicList<TItem>(FunctionCall call) => new(call);

    /// <inheritdoc />
    protected override object? GetInnerValue() =>
        Literal is not null ? Literal : Binding is not null ? Binding : Call;

    /// <summary>Deserializes and validates a <see cref="DynamicList{TItem}"/> from a wire <see cref="JsonNode"/>.</summary>
    /// <param name="node">The wire-format JSON node.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicList{TItem}"/> instance.</returns>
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
            if (obj.ContainsKey("path"))
            {
                return new DynamicList<TItem>(DataBinding.FromJson(obj, opts));
            }

            if (obj.ContainsKey("call"))
            {
                return new DynamicList<TItem>(FunctionCall.FromJson(obj, opts));
            }
        }

        throw new A2uiValidationError(
            $"Expected array of {typeof(TItem).Name}, DataBinding, or FunctionCall for DynamicList<{typeof(TItem).Name}>.");
    }
}
