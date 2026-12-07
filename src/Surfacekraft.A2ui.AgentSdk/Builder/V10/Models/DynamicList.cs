using System.Collections;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 dynamic typed array: literal list of <typeparamref name="TItem"/>,
/// <see cref="DataBinding"/> (<c>{"@path": "..."}</c>), or <see cref="FunctionCall"/> (<c>{"@call": "..."}</c>).
/// </summary>
/// <typeparam name="TItem">The element type of the list.</typeparam>
[CollectionBuilder(typeof(DynamicListBuilder), nameof(DynamicListBuilder.Create))]
public sealed class DynamicList<TItem> : BuilderUnionValue, IEnumerable<TItem>
{
    /// <summary>Literal list of items, if constructed from a constant collection.</summary>
    public IReadOnlyList<TItem>? Literal { get; }

    /// <summary>Data model binding, if constructed from a <see cref="DataBinding"/>.</summary>
    public DataBinding? Binding { get; }

    /// <summary>Function call expression, if constructed from a <see cref="FunctionCall"/>.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a new <see cref="DynamicList{TItem}"/> from a sequence of literal items.</summary>
    /// <param name="items">The literal items.</param>
    public DynamicList(IEnumerable<TItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Literal = items.ToList();
    }

    /// <summary>Initializes a new <see cref="DynamicList{TItem}"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data binding.</param>
    public DynamicList(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a new <see cref="DynamicList{TItem}"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The function call.</param>
    public DynamicList(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <inheritdoc />
    public IEnumerator<TItem> GetEnumerator() => (Literal ?? []).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Implicitly converts an array of <typeparamref name="TItem"/> to a <see cref="DynamicList{TItem}"/>.</summary>
    /// <param name="items">The array of items.</param>
    /// <returns>A <see cref="DynamicList{TItem}"/> wrapping <paramref name="items"/>.</returns>
    public static implicit operator DynamicList<TItem>(TItem[] items) => new(items);

    /// <summary>Implicitly converts a list of <typeparamref name="TItem"/> to a <see cref="DynamicList{TItem}"/>.</summary>
    /// <param name="items">The list of items.</param>
    /// <returns>A <see cref="DynamicList{TItem}"/> wrapping <paramref name="items"/>.</returns>
    public static implicit operator DynamicList<TItem>(List<TItem> items) => new(items);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicList{TItem}"/>.</summary>
    /// <param name="binding">The data binding.</param>
    /// <returns>A <see cref="DynamicList{TItem}"/> wrapping <paramref name="binding"/>.</returns>
    public static implicit operator DynamicList<TItem>(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicList{TItem}"/>.</summary>
    /// <param name="call">The function call.</param>
    /// <returns>A <see cref="DynamicList{TItem}"/> wrapping <paramref name="call"/>.</returns>
    public static implicit operator DynamicList<TItem>(FunctionCall call) => new(call);

    /// <inheritdoc />
    protected override object? GetInnerValue() =>
        Literal is not null ? Literal : Binding is not null ? Binding : Call;

    /// <summary>Deserializes and validates a <see cref="DynamicList{TItem}"/> from a JSON node.</summary>
    /// <param name="node">The wire-format JSON array, <c>@path</c> object, or <c>@call</c> object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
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
