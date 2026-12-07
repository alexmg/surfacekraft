using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 dynamic string list: literal string list, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(DynamicStringList), nameof(Create))]
public sealed class DynamicStringList : IBuilderValue, IEnumerable<string>
{
    /// <summary>Literal list of strings, if constructed from a constant collection.</summary>
    public IReadOnlyList<string>? Literal { get; }

    /// <summary>Data model binding, if constructed from a <see cref="DataBinding"/>.</summary>
    public DataBinding? Binding { get; }

    /// <summary>Function call expression, if constructed from a <see cref="FunctionCall"/>.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a new <see cref="DynamicStringList"/> from a sequence of literal strings.</summary>
    /// <param name="values">The literal string values.</param>
    public DynamicStringList(IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Literal = values.ToList();
    }

    /// <summary>Initializes a new <see cref="DynamicStringList"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data binding.</param>
    public DynamicStringList(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a new <see cref="DynamicStringList"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The function call.</param>
    public DynamicStringList(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Collection-expression factory method creating a <see cref="DynamicStringList"/> from a span of strings.</summary>
    /// <param name="values">The literal string values.</param>
    /// <returns>A new <see cref="DynamicStringList"/> containing <paramref name="values"/>.</returns>
    public static DynamicStringList Create(ReadOnlySpan<string> values) => new(values.ToArray());

    /// <inheritdoc />
    public IEnumerator<string> GetEnumerator() => (Literal ?? []).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Implicitly converts a string array to a <see cref="DynamicStringList"/>.</summary>
    /// <param name="values">The string array.</param>
    /// <returns>A <see cref="DynamicStringList"/> wrapping <paramref name="values"/>.</returns>
    public static implicit operator DynamicStringList(string[] values) => new(values);

    /// <summary>Implicitly converts a string list to a <see cref="DynamicStringList"/>.</summary>
    /// <param name="values">The string list.</param>
    /// <returns>A <see cref="DynamicStringList"/> wrapping <paramref name="values"/>.</returns>
    public static implicit operator DynamicStringList(List<string> values) => new(values);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicStringList"/>.</summary>
    /// <param name="binding">The data binding.</param>
    /// <returns>A <see cref="DynamicStringList"/> wrapping <paramref name="binding"/>.</returns>
    public static implicit operator DynamicStringList(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicStringList"/>.</summary>
    /// <param name="call">The function call.</param>
    /// <returns>A <see cref="DynamicStringList"/> wrapping <paramref name="call"/>.</returns>
    public static implicit operator DynamicStringList(FunctionCall call) => new(call);

    /// <summary>Serializes this dynamic string list to a <see cref="JsonNode"/>.</summary>
    /// <returns>The serialized JSON array, binding object, or function call object.</returns>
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

    /// <summary>Deserializes and validates a <see cref="DynamicStringList"/> from a JSON node.</summary>
    /// <param name="node">The wire-format JSON string array, <c>@path</c> object, or <c>@call</c> object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicStringList"/> instance.</returns>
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
