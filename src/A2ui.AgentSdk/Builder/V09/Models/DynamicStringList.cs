using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V09;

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
