using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Builder;

/// <summary>
/// State threaded through a two-pass flatten of a <see cref="ComponentBuilderNode"/> tree.
/// </summary>
internal sealed class FlattenContext
{
    private sealed class ReferenceEqualityComparer<T> : IEqualityComparer<T> where T : class
    {
        public static readonly ReferenceEqualityComparer<T> Instance = new();
        public bool Equals(T? x, T? y) => ReferenceEquals(x, y);
        public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
    }

    public FlattenContext(
        string prefix,
        IdAllocator? allocator = null,
        HashSet<string>? reserved = null)
    {
        Prefix = prefix;
        Allocator = allocator;
        Reserved = reserved ?? new HashSet<string>(StringComparer.Ordinal);
    }

    public string Prefix { get; }
    public IdAllocator? Allocator { get; }
    public HashSet<string> Reserved { get; }
    public List<JsonObject> Components { get; } = [];
    public Dictionary<ComponentBuilderNode, string> Assigned { get; } = new(ReferenceEqualityComparer<ComponentBuilderNode>.Instance);
    public HashSet<ComponentBuilderNode> Visited { get; } = new(ReferenceEqualityComparer<ComponentBuilderNode>.Instance);

    /// <summary>True during Pass 1 while reserving author-supplied IDs before allocation.</summary>
    public bool Scanning => Allocator is null;
}

/// <summary>
/// Converts hierarchical <see cref="ComponentBuilderNode"/> trees into the flat A2UI wire
/// component list using two-pass ID reservation and depth-first post-order emission
/// (matches upstream <c>a2ui.builder.core.flattener.flatten_component_tree</c>).
/// </summary>
public static class ComponentTreeFlattener
{
    /// <summary>Flattens a single builder subtree into depth-first post-order A2UI component objects.</summary>
    public static List<JsonObject> Flatten(ComponentBuilderNode root, string? rootId = null)
    {
        ArgumentNullException.ThrowIfNull(root);

        if (root is ComponentRef)
        {
            return [];
        }

        var prefix = !string.IsNullOrEmpty(rootId)
            ? rootId
            : !string.IsNullOrEmpty(root.Id)
                ? root.Id
                : "root";

        // Pass 1: reserve author-supplied IDs so allocation cannot collide with one.
        var scan = new FlattenContext(prefix);
        EmitComponent(root, scan);
        if (!string.IsNullOrEmpty(rootId))
        {
            scan.Reserved.Add(rootId);
        }

        // Pass 2: allocate and emit in depth-first post-order.
        var allocator = new IdAllocator(prefix, scan.Reserved);
        var context = new FlattenContext(prefix, allocator, scan.Reserved);
        var resolvedRootId = !string.IsNullOrEmpty(rootId)
            ? rootId
            : !string.IsNullOrEmpty(root.Id)
                ? root.Id
                : allocator.Allocate(root.Component);
        context.Assigned[root] = resolvedRootId;

        // DumpComponent emits root's descendants first so root lands last.
        var payload = DumpComponent(root, resolvedRootId, context);
        context.Components.Add(payload);
        return context.Components;
    }

    /// <summary>
    /// Flattens a sequence of independent root component trees, each in its own scope.
    /// When <paramref name="rootId"/> is provided, each root uses <c>{rootId}_{index}</c>.
    /// </summary>
    public static List<JsonObject> Flatten(IEnumerable<ComponentBuilderNode> roots, string? rootId = null)
    {
        ArgumentNullException.ThrowIfNull(roots);

        var components = new List<JsonObject>();
        var index = 0;
        foreach (var item in roots)
        {
            var itemRootId = !string.IsNullOrEmpty(rootId) ? $"{rootId}_{index}" : null;
            components.AddRange(Flatten(item, rootId: itemRootId));
            index++;
        }

        return components;
    }

    internal static JsonObject DumpComponent(
        ComponentBuilderNode node,
        string componentId,
        FlattenContext context)
    {
        var payload = node.SerializeToJson(context);
        var componentName = payload["component"]?.GetValue<string>() ?? node.Component;

        var ordered = new JsonObject
        {
            ["component"] = componentName,
            ["id"] = componentId,
        };

        foreach (var (key, value) in payload)
        {
            if (key is "component" or "id")
            {
                continue;
            }

            ordered[key] = value?.DeepClone();
        }

        return ordered;
    }

    internal static string EmitComponent(ComponentBuilderNode node, FlattenContext context)
    {
        if (node is ComponentRef)
        {
            return node.Id ?? string.Empty;
        }

        if (context.Scanning)
        {
            if (!context.Visited.Add(node))
            {
                return node.Id ?? string.Empty;
            }

            if (!string.IsNullOrEmpty(node.Id))
            {
                context.Reserved.Add(node.Id);
                context.Reserved.Add($"{context.Prefix}__{node.Id}");
            }

            node.ScanChildSlots(context);
            return node.Id ?? string.Empty;
        }

        if (context.Assigned.TryGetValue(node, out var existing))
        {
            return existing;
        }

        var allocated = context.Allocator!.Allocate(node.Component, preferredId: node.Id);
        context.Assigned[node] = allocated;
        context.Components.Add(DumpComponent(node, allocated, context));
        return allocated;
    }

    internal static void ScanValue(object? value, FlattenContext context)
    {
        switch (value)
        {
            case null:
                return;
            case ComponentRef:
                return;
            case ComponentBuilderNode child:
                EmitComponent(child, context);
                return;
            case IBuilderValue builderValue:
                builderValue.ScanChildSlots(context);
                return;
            case BuilderBaseModel model:
                model.ScanChildSlots(context);
                return;
            case IDictionary dict:
                foreach (DictionaryEntry entry in dict)
                {
                    ScanValue(entry.Value, context);
                }
                return;
            case IEnumerable seq when value is not string and not JsonNode:
                foreach (var item in seq)
                {
                    ScanValue(item, context);
                }
                return;
        }
    }

    internal static JsonNode? SerializeValue(object? value, FlattenContext? context)
    {
        switch (value)
        {
            case null:
                return null;

            case ComponentRef compRef:
                return context is null
                    ? compRef.SerializeToJson(null)
                    : JsonValue.Create(compRef.Id ?? string.Empty);

            case ComponentBuilderNode child:
                return context is null
                    ? child.SerializeToJson(null)
                    : JsonValue.Create(EmitComponent(child, context));

            case IBuilderValue builderValue:
                return builderValue.ToJsonNode(context);

            case IOpenEnum openEnum:
                return JsonValue.Create(openEnum.Value);

            case BuilderBaseModel model:
                return model.SerializeToJson(context);

            case JsonNode jsonNode:
                return jsonNode.DeepClone();

            case JsonElement jsonElement:
                return JsonNode.Parse(jsonElement.GetRawText());

            case string s:
                return JsonValue.Create(s);

            case bool b:
                return JsonValue.Create(b);

            case int i:
                return JsonValue.Create(i);

            case long l:
                return JsonValue.Create(l);

            case double d:
                return JsonValue.Create(d);

            case float f:
                return JsonValue.Create(f);

            case decimal dec:
                return JsonValue.Create(dec);

            case short sh:
                return JsonValue.Create(sh);

            case ushort ush:
                return JsonValue.Create(ush);

            case uint ui:
                return JsonValue.Create(ui);

            case ulong ul:
                return JsonValue.Create(ul);

            case byte by:
                return JsonValue.Create(by);

            case sbyte sby:
                return JsonValue.Create(sby);

            case Guid guid:
                return JsonValue.Create(guid);

            case DateTimeOffset dto:
                return JsonValue.Create(dto);

            case DateTime dt:
                return JsonValue.Create(dt);

            case Uri uri:
                return JsonValue.Create(uri.OriginalString);

            case Enum enumVal:
                return JsonValue.Create(enumVal.ToString());

            case IDictionary<string, object?> typedDict:
            {
                var obj = new JsonObject();
                foreach (var (k, v) in typedDict)
                {
                    obj[k] = SerializeValue(v, context);
                }
                return obj;
            }

            case IReadOnlyDictionary<string, object?> roDict:
            {
                var obj = new JsonObject();
                foreach (var (k, v) in roDict)
                {
                    obj[k] = SerializeValue(v, context);
                }
                return obj;
            }

            case IDictionary dict:
            {
                var obj = new JsonObject();
                foreach (DictionaryEntry entry in dict)
                {
                    var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty;
                    obj[key] = SerializeValue(entry.Value, context);
                }
                return obj;
            }

            case IEnumerable seq:
            {
                var arr = new JsonArray();
                foreach (var item in seq)
                {
                    arr.Add(SerializeValue(item, context));
                }
                return arr;
            }

            default:
                return SerializeArbitraryObjectFallback(value);
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "All A2UI builder models, unions, enums, JsonNodes, primitives, dictionaries, and sequences are serialized without reflection above; this fallback is only reached if a caller supplies an untyped user POCO.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "All A2UI builder models, unions, enums, JsonNodes, primitives, dictionaries, and sequences are serialized without dynamic code above; this fallback is only reached if a caller supplies an untyped user POCO.")]
    private static JsonNode? SerializeArbitraryObjectFallback(object value) =>
        JsonSerializer.SerializeToNode(value);
}

/// <summary>
/// Transport-agnostic container holding a root <see cref="ComponentBuilderNode"/> and an optional
/// <see cref="SurfaceId"/> (matches upstream <c>a2ui.builder.core.tree.ComponentTree</c>).
/// </summary>
public sealed class ComponentTree
{
    public ComponentTree(ComponentBuilderNode root, string? surfaceId = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        Root = root;
        SurfaceId = surfaceId;
    }

    public ComponentBuilderNode Root { get; }
    public string? SurfaceId { get; }

    /// <summary>Flattens the tree into wire-format A2UI component objects.</summary>
    public List<JsonObject> Flatten() =>
        ComponentTreeFlattener.Flatten(Root, rootId: !string.IsNullOrEmpty(Root.Id) ? Root.Id : "root");

    /// <summary>Flattens and serializes the component list to a JSON string.</summary>
    public string ToJson(bool indented = false)
    {
        var arr = new JsonArray(Flatten().Select(c => (JsonNode)c).ToArray());
        return arr.ToJsonString(new JsonSerializerOptions { WriteIndented = indented });
    }
}
