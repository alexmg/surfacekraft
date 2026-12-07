using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 dynamic string list: literal string list, <see cref="DataBinding"/>, or <see cref="FunctionCall"/>.</summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(DynamicStringList), nameof(Create))]
public sealed class DynamicStringList : IBuilderValue, IEnumerable<string>
{
    /// <summary>The literal list of strings, if this instance holds a literal array.</summary>
    public IReadOnlyList<string>? Literal { get; }

    /// <summary>The data binding, if this instance is bound to the data model.</summary>
    public DataBinding? Binding { get; }

    /// <summary>The client-side function call, if this instance is computed dynamically.</summary>
    public FunctionCall? Call { get; }

    /// <summary>Initializes a <see cref="DynamicStringList"/> from a literal sequence of strings.</summary>
    /// <param name="values">The literal string values.</param>
    public DynamicStringList(IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Literal = values.ToList();
    }

    /// <summary>Initializes a <see cref="DynamicStringList"/> from a <see cref="DataBinding"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public DynamicStringList(DataBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>Initializes a <see cref="DynamicStringList"/> from a <see cref="FunctionCall"/>.</summary>
    /// <param name="call">The client-side function call returning a string array.</param>
    public DynamicStringList(FunctionCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Call = call;
    }

    /// <summary>Creates a <see cref="DynamicStringList"/> from a span of strings (used by C# collection expressions).</summary>
    /// <param name="values">The literal string values.</param>
    /// <returns>A new <see cref="DynamicStringList"/>.</returns>
    public static DynamicStringList Create(ReadOnlySpan<string> values) => new(values.ToArray());

    /// <inheritdoc />
    public IEnumerator<string> GetEnumerator() => (Literal ?? []).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Implicitly converts a string array to a <see cref="DynamicStringList"/>.</summary>
    /// <param name="values">The literal string values.</param>
    public static implicit operator DynamicStringList(string[] values) => new(values);

    /// <summary>Implicitly converts a <see cref="List{T}"/> of strings to a <see cref="DynamicStringList"/>.</summary>
    /// <param name="values">The literal string values.</param>
    public static implicit operator DynamicStringList(List<string> values) => new(values);

    /// <summary>Implicitly converts a <see cref="DataBinding"/> to a <see cref="DynamicStringList"/>.</summary>
    /// <param name="binding">The data model binding.</param>
    public static implicit operator DynamicStringList(DataBinding binding) => new(binding);

    /// <summary>Implicitly converts a <see cref="FunctionCall"/> to a <see cref="DynamicStringList"/>.</summary>
    /// <param name="call">The client-side function call.</param>
    public static implicit operator DynamicStringList(FunctionCall call) => new(call);

    /// <summary>Serializes this dynamic string list to a wire-format <see cref="JsonNode"/>.</summary>
    /// <returns>The serialized JSON representation.</returns>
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

    /// <summary>Deserializes and validates a <see cref="DynamicStringList"/> from a wire <see cref="JsonNode"/>.</summary>
    /// <param name="node">The wire-format JSON node.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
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
